using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal sealed partial class FieldPainter
{
    private const int MaxFontDots = 2000;
    private const int InterpretationFontHeight = 18;
    private const int InterpretationFontWidth = 10;
    private const int InterpretationGap = 4;
    private const int MaxLinearWidth = 200_000;
    private const int MaxMatrixSize = 512;
    private const int QrOriginOffset = 10;

    private readonly MonoCanvas canvas;
    private readonly ITextEngine textEngine;
    private readonly IBarcodeEngine barcodeEngine;
    private readonly PrinterSettings settings;
    private readonly RenderOptions options;
    private readonly WorkBudget budget;
    private readonly StoredObjects stored;
    private readonly Action<WarningKind, string, int, string> warn;

    public FieldPainter(MonoCanvas canvas, ITextEngine textEngine, IBarcodeEngine barcodeEngine, PrinterSettings settings, RenderOptions options, WorkBudget budget, StoredObjects stored, Action<WarningKind, string, int, string> warn)
    {
        this.canvas = canvas;
        this.textEngine = textEngine;
        this.barcodeEngine = barcodeEngine;
        this.settings = settings;
        this.options = options;
        this.budget = budget;
        this.stored = stored;
        this.warn = warn;
    }

    public void Paint(FieldState field, string text, long x, long y, bool reverse)
    {
        DrawMode mode = reverse ? DrawMode.Xor : DrawMode.Set;

        if (field.Box != null)
        {
            PaintBox(field, field.Box, x, y, mode);
        }

        if (field.Shape != null)
        {
            PaintShape(field, field.Shape, x, y, mode);
        }

        if (field.Graphic != null)
        {
            var space = new LocalSpace(canvas, x, y, 0, field.UseTypeset ? field.Graphic.Height : 0, Rotation.None);
            space.Blit(field.Graphic, 0, 0, mode);
        }

        if (field.Recall != null)
        {
            PaintRecall(field, field.Recall, x, y, mode);
        }

        if (field.Data == null || text.Length == 0)
        {
            return;
        }

        if (field.Barcode != null)
        {
            PaintBarcode(field, field.Barcode, text, x, y, mode);
        }
        else if (field.Symbol != null)
        {
            PaintSymbol(field, field.Symbol, text, x, y, mode);
        }
        else
        {
            PaintText(field, text, x, y, mode);
        }
    }

    private void PaintBox(FieldState field, BoxSpec box, long x, long y, DrawMode mode)
    {
        int width = box.Width;
        int height = box.Height;
        int thickness = box.Thickness;
        DrawMode effective = box.White && mode != DrawMode.Xor ? DrawMode.Clear : mode;
        var space = new LocalSpace(canvas, x, y, 0, field.UseTypeset ? height : 0, Rotation.None);

        if (box.Rounding == 0)
        {
            if (2L * thickness >= Math.Min(width, height))
            {
                space.FillRect(0, 0, width, height, effective);
                return;
            }

            space.FillRect(0, 0, width, thickness, effective);
            space.FillRect(0, height - thickness, width, thickness, effective);
            space.FillRect(0, thickness, thickness, height - (2 * thickness), effective);
            space.FillRect(width - thickness, thickness, thickness, height - (2 * thickness), effective);
            return;
        }

        long originX = x;
        long originY = field.UseTypeset ? y - height : y;
        long columnStart = Math.Max(0, originX);
        long columnEnd = Math.Min(canvas.Width, originX + width);
        long rowStart = Math.Max(0, originY);
        long rowEnd = Math.Min(canvas.Height, originY + height);
        if (columnStart >= columnEnd || rowStart >= rowEnd)
        {
            return;
        }

        budget.Spend((columnEnd - columnStart) * (rowEnd - rowStart));
        int radius = (int)(((long)box.Rounding * Math.Min(width, height)) / 16);
        int innerRadius = Math.Max(0, radius - thickness);

        for (long row = rowStart; row < rowEnd; row++)
        {
            for (long column = columnStart; column < columnEnd; column++)
            {
                int localX = (int)(column - originX);
                int localY = (int)(row - originY);
                if (!InsideRounded(localX, localY, width, height, radius))
                {
                    continue;
                }

                if (InsideRounded(localX - thickness, localY - thickness, width - (2 * thickness), height - (2 * thickness), innerRadius))
                {
                    continue;
                }

                canvas.Plot(column, row, effective);
            }
        }
    }

    private static void ResolveOrigin(FieldState field, Rotation rotation, long x, long y, long blockWidth, long blockHeight, out long originX, out long originY)
    {
        originX = x;
        originY = y;
        if (field.UseTypeset)
        {
            return;
        }

        switch (rotation)
        {
            case Rotation.Clockwise90:
                originX = x + blockHeight;
                break;
            case Rotation.Rotate180:
                originX = x + blockWidth;
                originY = y + blockHeight;
                break;
            case Rotation.Clockwise270:
                originY = y + blockWidth;
                break;
        }
    }

    private static bool InsideRounded(int x, int y, int width, int height, int radius)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
        {
            return false;
        }

        if (radius <= 0)
        {
            return true;
        }

        double centerX = x + 0.5;
        double centerY = y + 0.5;
        double nearestX = Math.Clamp(centerX, radius, Math.Max(radius, width - radius));
        double nearestY = Math.Clamp(centerY, radius, Math.Max(radius, height - radius));
        double deltaX = centerX - nearestX;
        double deltaY = centerY - nearestY;
        return (deltaX * deltaX) + (deltaY * deltaY) <= (double)radius * radius;
    }

}
