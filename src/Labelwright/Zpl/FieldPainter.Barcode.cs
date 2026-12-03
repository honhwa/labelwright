using System;
using Labelwright.Barcodes;
using Labelwright.Drawing;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal sealed partial class FieldPainter
{
    private const int MaxRectModules = 1024;
    private const double HexPitchMillimetres = 0.88;
    private const double HexRowRatio = 0.8660254037844386;
    private const int BullseyeBands = 6;
    private const long BarcodeBaseCost = 20_000;
    private const long BarcodeCostPerChar = 3_000;

    private void PaintBarcode(FieldState field, BarcodeSpec spec, string data, long x, long y, DrawMode mode)
    {
        char orientation = spec.Orientation != '\0' ? spec.Orientation : settings.FieldOrientation;
        Rotation rotation = RotationParser.FromOrientation(orientation);
        int barHeight = Math.Clamp(spec.Height > 0 ? spec.Height : settings.BarHeight, 1, options.MaxHeightDots);

        var request = new BarcodeRequest(spec.Symbology, spec.Command, data, spec.Names, spec.Parameters)
        {
            Orientation = orientation,
            ModuleWidth = settings.ModuleWidth,
            Ratio = settings.Ratio,
            Height = barHeight,
            Interpretation = spec.Interpretation,
            InterpretationAbove = spec.InterpretationAbove,
            CheckDigit = spec.Check,
            Mode = spec.Mode,
            Model = spec.Model,
            Magnification = spec.Magnification,
            Dpmm = options.Dpmm,
        };

        budget.Spend(BarcodeBaseCost + (data.Length * BarcodeCostPerChar));
        BarcodeResult result = barcodeEngine.Encode(request);
        switch (result.Kind)
        {
            case BarcodeResultKind.NotSupported:
                warn(WarningKind.UnsupportedBarcode, spec.Command, spec.Position, result.FailureReason ?? "symbology " + spec.Symbology + " (" + spec.Command + ") is not supported by the barcode engine");
                return;
            case BarcodeResultKind.Empty:
                warn(WarningKind.InvalidData, spec.Command, spec.Position, result.FailureReason ?? "the data cannot be encoded in this symbology");
                return;
            case BarcodeResultKind.Linear:
                PaintLinear(field, spec, data, result.Linear!, x, y, rotation, barHeight, mode);
                return;
            case BarcodeResultKind.GuardedLinear:
                PaintGuarded(field, spec, result.GuardedLinear!, x, y, rotation, barHeight, mode);
                return;
            case BarcodeResultKind.HeightBars:
                PaintHeightBars(field, spec, result.HeightBars!, x, y, rotation, barHeight, mode);
                return;
            case BarcodeResultKind.Matrix:
                PaintSquareMatrix(field, spec, result.Matrix!, x, y, rotation, mode);
                return;
            case BarcodeResultKind.RectMatrix:
                PaintRectMatrix(field, spec, result.RectMatrix!, x, y, rotation, barHeight, mode);
                return;
            case BarcodeResultKind.HexGrid:
                PaintHexGrid(field, result.HexGrid!, x, y, rotation, mode);
                return;
        }
    }

    private static long SumRuns(int[] runs)
    {
        long total = 0;
        for (int i = 0; i < runs.Length && total <= MaxLinearWidth; i++)
        {
            total += Math.Max(0, runs[i]);
        }

        return Math.Min(total, MaxLinearWidth);
    }

    private void PaintLinear(FieldState field, BarcodeSpec spec, string data, LinearSymbol bars, long x, long y, Rotation rotation, int barHeight, DrawMode mode)
    {
        if (bars.Runs == null || bars.Runs.Length == 0)
        {
            return;
        }

        MonoMask? interpretation = null;
        if (spec.Interpretation)
        {
            string interpretationText = string.IsNullOrEmpty(bars.Text) ? data : bars.Text;
            interpretation = Render('A', InterpretationFontHeight, InterpretationFontWidth, interpretationText);
        }

        long gap = interpretation != null ? InterpretationGap : 0;
        long textHeight = interpretation?.Height ?? 0;
        long barsTop = spec.InterpretationAbove ? textHeight + gap : 0;
        long textTop = spec.InterpretationAbove ? 0 : barHeight + gap;

        budget.Spend(bars.Runs.Length);
        long symbolWidth = SumRuns(bars.Runs);
        long blockWidth = Math.Max(symbolWidth, interpretation?.Width ?? 0);
        long blockHeight = interpretation != null ? Math.Max(barsTop + barHeight, textTop + textHeight) : barHeight;
        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? barsTop + barHeight : 0, rotation);

        long cursor = 0;
        for (int i = 0; i < bars.Runs.Length && cursor <= MaxLinearWidth; i++)
        {
            int run = Math.Max(0, bars.Runs[i]);
            if ((i & 1) == 0 && run > 0)
            {
                space.FillRect(cursor, barsTop, run, barHeight, mode);
            }

            cursor += run;
        }

        if (interpretation != null)
        {
            long offset = Math.Max(0, (symbolWidth - interpretation.Width) / 2);
            space.Blit(interpretation, offset, textTop, mode);
        }
    }

    private void PaintGuarded(FieldState field, BarcodeSpec spec, GuardedLinearSymbol symbol, long x, long y, Rotation rotation, int barHeight, DrawMode mode)
    {
        int[] runs = symbol.Symbol.Runs;
        if (runs.Length == 0)
        {
            return;
        }

        budget.Spend(runs.Length);
        long symbolWidth = SumRuns(runs);
        bool showText = spec.Interpretation && symbol.TextGroups.Length > 0;
        bool above = symbol.TextAbove || spec.InterpretationAbove;

        long leftPad = 0;
        long rightEdge = symbolWidth;
        long textHeight = 0;
        var digitMasks = new MonoMask?[symbol.TextGroups.Length][];
        var slices = new long[symbol.TextGroups.Length];
        if (showText)
        {
            for (int g = 0; g < symbol.TextGroups.Length; g++)
            {
                TextGroup group = symbol.TextGroups[g];
                leftPad = Math.Max(leftPad, -(long)group.X);
                rightEdge = Math.Max(rightEdge, (long)group.X + group.Width);
                int count = Math.Max(1, group.Text.Length);
                long slice = Math.Max(1, group.Width / count);
                slices[g] = slice;
                int fontWidth = (int)Math.Min(InterpretationFontWidth, Math.Max(3, slice - 1));
                digitMasks[g] = new MonoMask?[group.Text.Length];
                for (int d = 0; d < group.Text.Length; d++)
                {
                    MonoMask? mask = Render('A', InterpretationFontHeight, fontWidth, group.Text[d].ToString());
                    digitMasks[g][d] = mask;
                    textHeight = Math.Max(textHeight, mask?.Height ?? 0);
                }
            }
        }

        long gap = showText ? InterpretationGap : 0;
        long barsTop = showText && above ? textHeight + gap : 0;
        long textTop = above ? 0 : barHeight + gap;
        long guardExtension = showText && !above ? gap + textHeight : 0;
        long blockWidth = leftPad + rightEdge;
        long blockHeight = barsTop + barHeight + guardExtension;
        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? barsTop + barHeight : 0, rotation);

        long cursor = leftPad;
        for (int i = 0; i < runs.Length && cursor <= MaxLinearWidth; i++)
        {
            int run = Math.Max(0, runs[i]);
            if ((i & 1) == 0 && run > 0)
            {
                bool extended = i < symbol.ExtendedRuns.Length && symbol.ExtendedRuns[i];
                space.FillRect(cursor, barsTop, run, barHeight + (extended ? guardExtension : 0), mode);
            }

            cursor += run;
        }

        if (!showText)
        {
            return;
        }

        for (int g = 0; g < symbol.TextGroups.Length; g++)
        {
            TextGroup group = symbol.TextGroups[g];
            for (int d = 0; d < digitMasks[g].Length; d++)
            {
                MonoMask? mask = digitMasks[g][d];
                if (mask == null)
                {
                    continue;
                }

                long left = leftPad + group.X + (d * slices[g]) + ((slices[g] - mask.Width) / 2);
                space.Blit(mask, left, textTop, mode);
            }
        }
    }

    private void PaintHeightBars(FieldState field, BarcodeSpec spec, HeightBarSymbol symbol, long x, long y, Rotation rotation, int barHeight, DrawMode mode)
    {
        if (symbol.TallBars.Length == 0)
        {
            return;
        }

        budget.Spend(symbol.TallBars.Length);
        MonoMask? interpretation = spec.Interpretation ? Render('A', InterpretationFontHeight, InterpretationFontWidth, symbol.Text) : null;
        long gap = interpretation != null ? InterpretationGap : 0;
        long textHeight = interpretation?.Height ?? 0;
        long barsTop = spec.InterpretationAbove ? textHeight + gap : 0;
        long textTop = spec.InterpretationAbove ? 0 : barHeight + gap;
        long symbolWidth = Math.Min(symbol.TotalWidth, MaxLinearWidth);
        long blockWidth = Math.Max(symbolWidth, interpretation?.Width ?? 0);
        long blockHeight = interpretation != null ? Math.Max(barsTop + barHeight, textTop + textHeight) : barHeight;
        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? barsTop + barHeight : 0, rotation);

        int shortHeight = Math.Max(1, (int)Math.Round(barHeight * 0.4));
        for (int i = 0; i < symbol.TallBars.Length; i++)
        {
            long left = (long)i * symbol.Pitch;
            if (left > MaxLinearWidth)
            {
                break;
            }

            int height = symbol.TallBars[i] ? barHeight : shortHeight;
            space.FillRect(left, barsTop + barHeight - height, symbol.BarWidth, height, mode);
        }

        if (interpretation != null)
        {
            space.Blit(interpretation, Math.Max(0, (symbolWidth - interpretation.Width) / 2), textTop, mode);
        }
    }

    private void PaintSquareMatrix(FieldState field, BarcodeSpec spec, MatrixSymbol matrix, long x, long y, Rotation rotation, DrawMode mode)
    {
        if (matrix.Size <= 0 || matrix.Size > MaxMatrixSize)
        {
            return;
        }

        int magnification = Math.Clamp(spec.Magnification, 1, 10);
        long yOffset = spec.Symbology == BarcodeSymbology.QrCode ? QrOriginOffset : 0;
        PaintCells(field, matrix.Size, matrix.Size, magnification, magnification, yOffset, matrix.Get, x, y, rotation, mode);
    }

    private void PaintRectMatrix(FieldState field, BarcodeSpec spec, RectMatrixSymbol matrix, long x, long y, Rotation rotation, int barHeight, DrawMode mode)
    {
        if (matrix.Width <= 0 || matrix.Height <= 0 || matrix.Width > MaxRectModules || matrix.Height > MaxRectModules)
        {
            return;
        }

        int cellWidth;
        int cellHeight;
        switch (spec.Symbology)
        {
            case BarcodeSymbology.Pdf417:
                cellWidth = Math.Clamp(settings.ModuleWidth, 1, 10);
                cellHeight = Math.Clamp(spec.Height > 0 ? spec.Height : barHeight / matrix.Height, 1, 1000);
                break;
            case BarcodeSymbology.DataMatrix:
                cellWidth = Math.Clamp(spec.Height > 0 ? spec.Height : (int)Math.Round((double)barHeight / matrix.Height), 1, 100);
                cellHeight = cellWidth;
                break;
            default:
                cellWidth = Math.Clamp(spec.Magnification, 1, 10);
                cellHeight = cellWidth;
                break;
        }

        PaintCells(field, matrix.Width, matrix.Height, cellWidth, cellHeight, 0, matrix.Get, x, y, rotation, mode);
    }

    private void PaintCells(FieldState field, int columns, int rows, int cellWidth, int cellHeight, long yOffset, Func<int, int, bool> isDark, long x, long y, Rotation rotation, DrawMode mode)
    {
        long extentX = (long)columns * cellWidth;
        long extentY = (long)rows * cellHeight;
        if (extentX > MaxLinearWidth || extentY > MaxLinearWidth)
        {
            return;
        }

        long originYBase = field.UseTypeset ? y : y + yOffset;
        ResolveOrigin(field, rotation, x, originYBase, extentX, extentY, out long originX, out long originY);
        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? extentY : 0, rotation);
        budget.Spend((long)columns * rows);

        for (int row = 0; row < rows; row++)
        {
            int column = 0;
            while (column < columns)
            {
                if (!isDark(column, row))
                {
                    column++;
                    continue;
                }

                int runStart = column;
                while (column < columns && isDark(column, row))
                {
                    column++;
                }

                space.FillRect((long)runStart * cellWidth, (long)row * cellHeight, (long)(column - runStart) * cellWidth, cellHeight, mode);
            }
        }
    }

    private void PaintHexGrid(FieldState field, HexGridSymbol grid, long x, long y, Rotation rotation, DrawMode mode)
    {
        double pitch = Math.Max(2.0, HexPitchMillimetres * options.Dpmm);
        double rowPitch = pitch * HexRowRatio;
        double circumRadius = pitch / Math.Sqrt(3.0);
        double width = (grid.Columns + 0.5) * pitch;
        double height = ((grid.Rows - 1) * rowPitch) + (2 * circumRadius);
        long blockWidth = (long)Math.Ceiling(width);
        long blockHeight = (long)Math.Ceiling(height);
        if (blockWidth > MaxLinearWidth || blockHeight > MaxLinearWidth)
        {
            return;
        }

        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? blockHeight : 0, rotation);
        budget.Spend((long)grid.Rows * grid.Columns);

        double halfWidth = pitch / 2.0;
        for (int row = 0; row < grid.Rows; row++)
        {
            double centerY = circumRadius + (row * rowPitch);
            double rowShift = (row & 1) == 1 ? halfWidth : 0;
            for (int column = 0; column < grid.Columns; column++)
            {
                if (!grid.Get(row, column) || grid.IsBullseyeOrOrientation(row, column))
                {
                    continue;
                }

                double centerX = halfWidth + (column * pitch) + rowShift;
                FillHexagon(space, centerX, centerY, halfWidth, circumRadius, mode);
            }
        }

        PaintBullseye(space, grid, pitch, rowPitch, circumRadius, mode);
    }

    private static void FillHexagon(LocalSpace space, double centerX, double centerY, double halfWidth, double radius, DrawMode mode)
    {
        int top = (int)Math.Ceiling(centerY - radius - 0.5);
        int bottom = (int)Math.Floor(centerY + radius - 0.5);
        for (int line = top; line <= bottom; line++)
        {
            double distance = Math.Abs(line + 0.5 - centerY);
            if (distance > radius)
            {
                continue;
            }

            double reach = distance <= radius / 2 ? halfWidth : halfWidth * 2.0 * (radius - distance) / radius;
            long left = (long)Math.Round(centerX - reach);
            long right = (long)Math.Round(centerX + reach);
            space.FillRect(left, line, right - left, 1, mode);
        }
    }

    private void PaintBullseye(LocalSpace space, HexGridSymbol grid, double pitch, double rowPitch, double circumRadius, DrawMode mode)
    {
        double centerX = (grid.Columns / 2.0) * pitch;
        double centerY = circumRadius + (((grid.Rows - 1) / 2.0) * rowPitch);
        double band = rowPitch;
        int top = (int)Math.Floor(centerY - (band * BullseyeBands));
        int bottom = (int)Math.Ceiling(centerY + (band * BullseyeBands));
        for (int line = top; line <= bottom; line++)
        {
            double dy = Math.Abs(line + 0.5 - centerY);
            for (int ring = 0; ring < BullseyeBands; ring += 2)
            {
                double outerRadius = band * (ring + 1);
                double innerRadius = band * ring;
                if (dy >= outerRadius)
                {
                    continue;
                }

                double outerReach = Math.Sqrt((outerRadius * outerRadius) - (dy * dy));
                double innerReach = dy < innerRadius ? Math.Sqrt((innerRadius * innerRadius) - (dy * dy)) : 0;
                long outerLeft = (long)Math.Round(centerX - outerReach);
                long outerRight = (long)Math.Round(centerX + outerReach);
                if (innerReach <= 0)
                {
                    space.FillRect(outerLeft, line, outerRight - outerLeft, 1, mode);
                    continue;
                }

                long innerLeft = (long)Math.Round(centerX - innerReach);
                long innerRight = (long)Math.Round(centerX + innerReach);
                space.FillRect(outerLeft, line, innerLeft - outerLeft, 1, mode);
                space.FillRect(innerRight, line, outerRight - innerRight, 1, mode);
            }
        }
    }
}
