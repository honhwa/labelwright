#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Labelwright.Barcodes;

internal enum BarcodeResultKind
{
    NotSupported,
    Empty,
    Linear,
    GuardedLinear,
    HeightBars,
    Matrix,
    RectMatrix,
    HexGrid,
}

internal sealed class BarcodeResult
{
    public BarcodeResultKind Kind { get; private set; }

    public LinearSymbol? Linear { get; private set; }

    public GuardedLinearSymbol? GuardedLinear { get; private set; }

    public HeightBarSymbol? HeightBars { get; private set; }

    public MatrixSymbol? Matrix { get; private set; }

    public RectMatrixSymbol? RectMatrix { get; private set; }

    public HexGridSymbol? HexGrid { get; private set; }

    public string? FailureReason { get; private set; }

    public bool IsSupported => Kind != BarcodeResultKind.NotSupported;

    public bool HasContent => Kind != BarcodeResultKind.NotSupported && Kind != BarcodeResultKind.Empty;

    public static BarcodeResult NotSupported()
    {
        return new BarcodeResult { Kind = BarcodeResultKind.NotSupported };
    }

    public static BarcodeResult NotSupported(string reason)
    {
        return new BarcodeResult { Kind = BarcodeResultKind.NotSupported, FailureReason = reason };
    }

    public static BarcodeResult Empty()
    {
        return new BarcodeResult { Kind = BarcodeResultKind.Empty };
    }

    public static BarcodeResult Empty(string reason)
    {
        return new BarcodeResult { Kind = BarcodeResultKind.Empty, FailureReason = reason };
    }

    public static BarcodeResult From(LinearSymbol symbol)
    {
        return symbol.Runs.Length == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.Linear, Linear = symbol };
    }

    public static BarcodeResult From(GuardedLinearSymbol symbol)
    {
        return symbol.Symbol.Runs.Length == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.GuardedLinear, GuardedLinear = symbol };
    }

    public static BarcodeResult From(HeightBarSymbol symbol)
    {
        return symbol.TallBars.Length == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.HeightBars, HeightBars = symbol };
    }

    public static BarcodeResult From(MatrixSymbol symbol)
    {
        return symbol.Size == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.Matrix, Matrix = symbol };
    }

    public static BarcodeResult From(RectMatrixSymbol symbol)
    {
        return symbol.Width == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.RectMatrix, RectMatrix = symbol };
    }

    public static BarcodeResult From(HexGridSymbol symbol)
    {
        return symbol.Rows == 0 ? Empty() : new BarcodeResult { Kind = BarcodeResultKind.HexGrid, HexGrid = symbol };
    }
}

internal static class BarcodeFacade
{
    private static readonly HashSet<string> SupportedCommands = new HashSet<string>(StringComparer.Ordinal)
    {
        "BC", "B3", "B2", "BQ", "BE", "B8", "BU", "B9", "B5", "BS", "BA", "BK", "B1", "BM", "BP", "BJ", "BI", "BL", "BZ", "BX", "B7", "B0", "BO", "BD",
    };

    public static bool IsSupported(string command)
    {
        return SupportedCommands.Contains(NormalizeCommand(command));
    }

    public static BarcodeResult Encode(string command, IReadOnlyList<string?>? parameters, string? fieldData, int moduleWidth, double ratio)
    {
        try
        {
            return EncodeCore(NormalizeCommand(command), parameters ?? Array.Empty<string?>(), fieldData ?? string.Empty, BarcodeLimits.ClampModuleWidth(moduleWidth), BarcodeLimits.ClampRatio(ratio));
        }
        catch (Exception exception) when (exception is ArgumentException || exception is FormatException || exception is OverflowException || exception is InvalidOperationException || exception is IndexOutOfRangeException)
        {
            return BarcodeResult.Empty();
        }
    }

    private static string NormalizeCommand(string? command)
    {
        string text = (command ?? string.Empty).Trim().TrimStart('^').ToUpperInvariant();
        return text;
    }

    private static string Parameter(IReadOnlyList<string?> parameters, int index)
    {
        if (index < 0 || index >= parameters.Count)
        {
            return string.Empty;
        }

        string? value = parameters[index];
        return value == null ? string.Empty : value.Trim();
    }

    private static bool Flag(IReadOnlyList<string?> parameters, int index, bool defaultValue)
    {
        string value = Parameter(parameters, index);
        if (value.Length == 0)
        {
            return defaultValue;
        }

        char first = char.ToUpperInvariant(value[0]);
        if (first == 'Y' || first == '1')
        {
            return true;
        }

        return first == 'N' || first == '0' ? false : defaultValue;
    }

    private static int Number(IReadOnlyList<string?> parameters, int index, int defaultValue)
    {
        string value = Parameter(parameters, index);
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        return defaultValue;
    }

    private static char Letter(IReadOnlyList<string?> parameters, int index, char defaultValue)
    {
        string value = Parameter(parameters, index);
        return value.Length == 0 ? defaultValue : char.ToUpperInvariant(value[0]);
    }

    private static BarcodeResult EncodeCore(string command, IReadOnlyList<string?> parameters, string data, int moduleWidth, double ratio)
    {
        switch (command)
        {
            case "BC":
                return BarcodeResult.From(Code128.EncodeZpl(data, Letter(parameters, 5, 'N'), moduleWidth));
            case "B3":
                return BarcodeResult.From(Code39.Encode(data, Flag(parameters, 1, false), moduleWidth, ratio));
            case "B2":
                return BarcodeResult.From(Interleaved2of5.Encode(data, Flag(parameters, 4, false), moduleWidth, ratio));
            case "BL":
                return BarcodeResult.From(Code39.Encode(data, true, moduleWidth, ratio));
            case "BQ":
                return BarcodeResult.From(QrCode.EncodeZpl(data, Number(parameters, 1, 2)));
            case "BE":
                return BarcodeResult.From(EanUpc.EncodeEan13(data, moduleWidth));
            case "B8":
                return BarcodeResult.From(EanUpc.EncodeEan8(data, moduleWidth));
            case "BU":
                return BarcodeResult.From(EanUpc.EncodeUpcA(data, moduleWidth));
            case "B9":
                return BarcodeResult.From(EanUpc.EncodeUpcE(data, moduleWidth));
            case "BS":
                return BarcodeResult.From(EanUpc.EncodeAddOn(data, moduleWidth));
            case "BA":
                return BarcodeResult.From(Code93.Encode(data, moduleWidth, Flag(parameters, 4, false)));
            case "BK":
                return BarcodeResult.From(Codabar.Encode(data, Flag(parameters, 1, false), Letter(parameters, 5, 'A'), Letter(parameters, 6, 'A'), moduleWidth, ratio));
            case "B1":
                return BarcodeResult.From(Code11.Encode(data, Code11CheckDigits(Parameter(parameters, 1)), moduleWidth, ratio));
            case "BM":
                return BarcodeResult.From(Msi.Encode(data, Letter(parameters, 1, 'B'), Flag(parameters, 5, false), moduleWidth, ratio));
            case "BP":
                return BarcodeResult.From(Plessey.Encode(data, Flag(parameters, 1, false), moduleWidth, ratio));
            case "BJ":
            case "BI":
                return BarcodeResult.From(TwoOfFive.Encode(data, false, moduleWidth, ratio));
            case "BZ":
                int type = Number(parameters, 4, 0);
                return type > 1 ? BarcodeResult.NotSupported() : BarcodeResult.From(Postnet.Encode(data, type == 1, moduleWidth));
            case "B5":
                return BarcodeResult.From(Postnet.Encode(data, true, moduleWidth));
            case "BX":
                return BarcodeResult.From(DataMatrix.Encode(data, DataMatrixParameters(parameters)));
            case "B7":
                return BarcodeResult.From(Pdf417.Encode(data, Pdf417Parameters(parameters, moduleWidth)));
            case "B0":
            case "BO":
                return BarcodeResult.From(Aztec.Encode(data, new AztecOptions { ErrorControl = Number(parameters, 3, 0) }));
            case "BD":
                return BarcodeResult.From(MaxiCode.Encode(data, Number(parameters, 0, 2)));
            default:
                return BarcodeResult.NotSupported();
        }
    }

    private static int Code11CheckDigits(string value)
    {
        if (value.Length == 0)
        {
            return 1;
        }

        char first = char.ToUpperInvariant(value[0]);
        if (first == '2')
        {
            return 2;
        }

        return first == 'N' || first == '0' ? 0 : 1;
    }

    private static DataMatrixOptions DataMatrixParameters(IReadOnlyList<string?> parameters)
    {
        string escape = Parameter(parameters, 6);
        return new DataMatrixOptions
        {
            Quality = Number(parameters, 2, 200),
            Columns = Math.Max(0, Number(parameters, 3, 0)),
            Rows = Math.Max(0, Number(parameters, 4, 0)),
            FormatId = Number(parameters, 5, 6),
            Escape = escape.Length == 0 ? '_' : escape[0],
            Rectangular = Number(parameters, 7, 1) == 2,
        };
    }

    private static Pdf417Options Pdf417Parameters(IReadOnlyList<string?> parameters, int moduleWidth)
    {
        int rowHeightDots = Number(parameters, 1, 0);
        int rowHeightModules = rowHeightDots <= 0 ? 3 : Math.Max(1, (rowHeightDots + moduleWidth / 2) / moduleWidth);
        return new Pdf417Options
        {
            SecurityLevel = Math.Max(0, Number(parameters, 2, 0)),
            Columns = Math.Max(0, Number(parameters, 3, 0)),
            Rows = Math.Max(0, Number(parameters, 4, 0)),
            Truncated = Flag(parameters, 5, false),
            RowHeightModules = rowHeightModules,
        };
    }
}
