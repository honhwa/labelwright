using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal sealed partial class LabelInterpreter
{
    private const int CoordinateLimit = 1_000_000;
    private const int DimensionLimit = 100_000;

    private readonly RenderOptions options;
    private readonly ITextEngine textEngine;
    private readonly IBarcodeEngine barcodeEngine;
    private readonly WorkBudget budget;
    private readonly WarningSink warnings;
    private readonly StoredObjects stored;
    private readonly PrinterSettings settings = new PrinterSettings();
    private readonly FieldState field = new FieldState();
    private readonly ZplParams parameters = new ZplParams();
    private readonly Dictionary<int, string> variables = new Dictionary<int, string>();
    private readonly DateTime clockNow;

    private ZplScanner scanner;
    private int labelWidth;
    private int labelHeight;
    private int homeX;
    private int homeY;
    private int labelShift;
    private int labelTop;
    private bool reverseAll;
    private bool inverted;
    private bool mirrored;
    private int cursorX;
    private int cursorY;
    private int fieldCount;
    private double unitScale = 1.0;
    private double resolutionScale = 1.0;

    private string input = string.Empty;
    private int positionBase;
    private bool runningStoredFormat;
    private string? storingFormat;
    private int storingStart;
    private string? recallFormat;
    private int recallPosition;
    private string? imageSaveName;
    private bool imageSavePrint = true;
    private MonoCanvas? canvas;
    private FieldPainter? painter;

    public LabelInterpreter(RenderOptions options, ITextEngine textEngine, IBarcodeEngine barcodeEngine, WorkBudget budget)
    {
        this.options = options;
        this.textEngine = textEngine;
        this.barcodeEngine = barcodeEngine;
        this.budget = budget;
        warnings = new WarningSink(options.MaxWarnings);
        stored = new StoredObjects(options);
        clockNow = options.FixedClock ?? DateTime.Now;
        labelWidth = options.WidthDots;
        labelHeight = options.HeightDots;
        double scale = options.Dpmm / 8.0;
        settings.DefaultFontHeight = Math.Max(1, (int)Math.Round(9 * scale));
        settings.DefaultFontWidth = Math.Max(1, (int)Math.Round(5 * scale));
    }

    public IReadOnlyList<RenderWarning> Warnings => warnings.Items;

    public void Run(string zpl, Action<MonoCanvas> onLabel)
    {
        WorkBudget? previous = WorkBudget.Enter(budget);
        try
        {
            RunCore(zpl, onLabel);
        }
        finally
        {
            WorkBudget.Leave(previous);
        }
    }

    private void RunCore(string zpl, Action<MonoCanvas> onLabel)
    {
        if (zpl.Length > options.MaxInputLength)
        {
            throw new ZplLimitException("MaxInputLength", "The input is longer than the configured limit.");
        }

        input = zpl;
        positionBase = 0;
        scanner = new ZplScanner(zpl);
        int labelsStarted = 0;
        bool hasContent = false;

        while (scanner.Next(out ZplCommand command))
        {
            budget.Spend(8);
            parameters.ResetClamps();

            if (command.Id == CommandId.StartLabel)
            {
                if (canvas != null && storingFormat != null)
                {
                    StoreFormat(command.Position);
                }
                else if (canvas != null && hasContent)
                {
                    EmitLabel(onLabel);
                }

                labelsStarted++;
                if (labelsStarted > options.MaxLabels)
                {
                    throw new ZplLimitException("MaxLabels", "The input contains more labels than the configured limit.");
                }

                BeginLabel();
                hasContent = false;
                continue;
            }

            if (canvas == null)
            {
                ExecuteOutsideLabel(command);
                continue;
            }

            if (storingFormat != null && command.Id != CommandId.EndLabel)
            {
                continue;
            }

            if (command.Id == CommandId.EndLabel)
            {
                if (storingFormat != null)
                {
                    StoreFormat(command.Position);
                }
                else
                {
                    EmitLabel(onLabel);
                }

                hasContent = false;
                continue;
            }

            hasContent = true;
            Execute(command);
            ReportClamps(command);
        }

        if (canvas != null && storingFormat != null)
        {
            StoreFormat(input.Length);
        }
        else if (canvas != null && hasContent)
        {
            EmitLabel(onLabel);
        }
    }

    private void EmitLabel(Action<MonoCanvas> onLabel)
    {
        MonoCanvas? finished = FinishLabel();
        if (finished != null)
        {
            onLabel(finished);
        }
    }

    private void StoreFormat(int endPosition)
    {
        string name = storingFormat ?? string.Empty;
        int start = Math.Min(storingStart, input.Length);
        int end = Math.Clamp(endPosition, start, input.Length);
        string text = input.Substring(start, end - start);
        if (!stored.TryStoreFormat(name, text, out string failure))
        {
            Warn(WarningKind.LimitedOutput, "^DF", storingStart, failure);
        }

        storingFormat = null;
        canvas = null;
        painter = null;
        field.Reset();
    }

    private void BeginLabel()
    {
        ZplScanner probe = scanner;
        while (probe.Next(out ZplCommand command))
        {
            if (command.Id == CommandId.StartLabel || command.Id == CommandId.EndLabel)
            {
                break;
            }

            if (command.Id == CommandId.MeasurementUnits || command.Id == CommandId.ResolutionMode)
            {
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                ApplyUnits(command);
            }
            else if (command.Id == CommandId.PrintWidth)
            {
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                labelWidth = Dots(0, labelWidth, 1, options.MaxWidthDots);
            }
            else if (command.Id == CommandId.LabelLength)
            {
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                labelHeight = Dots(0, labelHeight, 1, options.MaxHeightDots);
            }
        }

        if ((long)labelWidth * labelHeight > options.MaxTotalPixels)
        {
            throw new ZplLimitException("MaxTotalPixels", "The label is larger than the configured pixel limit.");
        }

        canvas = new MonoCanvas(labelWidth, labelHeight, budget);
        painter = new FieldPainter(canvas, textEngine, barcodeEngine, settings, options, budget, stored, AddWarning);
        homeX = 0;
        homeY = 0;
        labelShift = 0;
        labelTop = 0;
        reverseAll = false;
        cursorX = 0;
        cursorY = 0;
        fieldCount = 0;
        recallFormat = null;
        imageSaveName = null;
        imageSavePrint = true;
        variables.Clear();
        field.Reset();
    }

    private MonoCanvas? FinishLabel()
    {
        FlushField();
        if (recallFormat != null)
        {
            RunRecalledFormat();
        }

        MonoCanvas finished = canvas!;
        canvas = null;
        painter = null;

        if (imageSaveName != null)
        {
            SaveImage(finished);
            if (!imageSavePrint)
            {
                return null;
            }
        }

        if (mirrored)
        {
            finished = finished.Mirrored();
        }

        return inverted ? finished.Rotated180() : finished;
    }

    private void SaveImage(MonoCanvas finished)
    {
        var mask = new MonoMask(finished.Width, finished.Height, (byte[])finished.Bits.Clone());
        if (!stored.TryStoreGraphic(imageSaveName!, mask, out string failure))
        {
            Warn(WarningKind.LimitedOutput, "^IS", 0, failure);
        }
    }

    private void RunRecalledFormat()
    {
        string name = recallFormat!;
        recallFormat = null;
        if (!stored.TryGetFormat(name, out string text))
        {
            Warn(WarningKind.MissingStoredObject, "^XF", recallPosition, "no format named " + name + " is stored");
            return;
        }

        string savedInput = input;
        ZplScanner savedScanner = scanner;
        int savedBase = positionBase;
        input = text;
        scanner = new ZplScanner(text);
        scanner.SetFormatPrefix(savedScanner.FormatPrefix);
        scanner.SetControlPrefix(savedScanner.ControlPrefix);
        positionBase = recallPosition;
        runningStoredFormat = true;
        try
        {
            while (scanner.Next(out ZplCommand command))
            {
                budget.Spend(8);
                parameters.ResetClamps();
                if (command.Id == CommandId.StartLabel || command.Id == CommandId.EndLabel || command.Id == CommandId.DownloadFormat || command.Id == CommandId.RecallFormat)
                {
                    Warn(WarningKind.Unsupported, command.Name, command.Position, "format boundaries and recalls inside a stored format are ignored");
                    continue;
                }

                Execute(command);
                ReportClamps(command);
            }

            FlushField();
        }
        finally
        {
            runningStoredFormat = false;
            input = savedInput;
            scanner = savedScanner;
            positionBase = savedBase;
        }
    }

    private void AddWarning(WarningKind kind, string command, int position, string message)
    {
        warnings.Add(kind, command, positionBase + position, message);
    }

    private void Warn(WarningKind kind, string command, int position, string message)
    {
        warnings.Add(kind, command, position, message);
    }

    private void Warn(WarningKind kind, ZplCommand command, string message)
    {
        warnings.Add(kind, command.Name, positionBase + command.Position, message);
    }

    private void ReportClamps(ZplCommand command)
    {
        if (parameters.ClampedCount > 0)
        {
            Warn(WarningKind.ClampedValue, command, "a parameter was outside its valid range and was clamped");
            parameters.ResetClamps();
        }
    }

    private void FlushPendingField()
    {
        if (field.HasContent)
        {
            FlushField();
        }
    }

    private void FlushField()
    {
        if (field.FieldNumber > 0 && recallFormat != null && !runningStoredFormat && field.Data != null)
        {
            if (variables.Count < options.MaxFieldVariables || variables.ContainsKey(field.FieldNumber))
            {
                variables[field.FieldNumber] = field.Data;
            }
            else
            {
                Warn(WarningKind.LimitedOutput, "^FN", 0, "the field variable limit was reached");
            }

            field.Reset();
            return;
        }

        if (field.FieldNumber > 0 && runningStoredFormat && variables.TryGetValue(field.FieldNumber, out string? value))
        {
            field.Data = value;
        }

        if (field.HasContent && painter != null)
        {
            fieldCount++;
            if (fieldCount > options.MaxFieldsPerLabel)
            {
                throw new ZplLimitException("MaxFieldsPerLabel", "The label contains more fields than the configured limit.");
            }

            PaintCurrentField();
        }

        field.Reset();
    }

    private void PaintCurrentField()
    {
        string text = field.Data == null ? string.Empty : FieldTextDecoder.Decode(field.Data, field.HexEnabled, field.HexIndicator, settings, textEngine);
        if (field.ClockPrimary != '\0' && text.Length > 0)
        {
            DateTime secondary = ClockFormatter.Offset(clockNow, settings.SecondaryOffset[0], settings.SecondaryOffset[1], settings.SecondaryOffset[2], settings.SecondaryOffset[3], settings.SecondaryOffset[4], settings.SecondaryOffset[5]);
            DateTime tertiary = ClockFormatter.Offset(clockNow, settings.TertiaryOffset[0], settings.TertiaryOffset[1], settings.TertiaryOffset[2], settings.TertiaryOffset[3], settings.TertiaryOffset[4], settings.TertiaryOffset[5]);
            text = ClockFormatter.Apply(text, field.ClockPrimary, field.ClockSecondary, field.ClockTertiary, clockNow, secondary, tertiary);
        }

        long x = (long)homeX + cursorX - labelShift;
        long y = (long)homeY + cursorY + labelTop;
        try
        {
            painter!.Paint(field, text, x, y, field.Reverse || reverseAll);
        }
        catch (Exception exception) when (exception is not (ZplLimitException or OperationCanceledException or OutOfMemoryException or InsufficientMemoryException))
        {
        }
    }
}
