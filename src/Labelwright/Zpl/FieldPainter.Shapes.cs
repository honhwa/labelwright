using Labelwright.Text.UserFonts;
using System;
using Labelwright.Drawing;

namespace Labelwright.Zpl;

internal sealed partial class FieldPainter
{
    private void PaintShape(FieldState field, ShapeSpec shape, long x, long y, DrawMode mode)
    {
        int width = shape.Width;
        int height = shape.Height;
        DrawMode effective = shape.White && mode != DrawMode.Xor ? DrawMode.Clear : mode;
        long originX = x;
        long originY = field.UseTypeset ? y - height : y;

        if (shape.Kind == ShapeKind.DiagonalRight || shape.Kind == ShapeKind.DiagonalLeft)
        {
            PaintDiagonal(shape, originX, originY, effective);
            return;
        }

        long columnStart = Math.Max(0, originX);
        long columnEnd = Math.Min(canvas.Width, originX + width);
        long rowStart = Math.Max(0, originY);
        long rowEnd = Math.Min(canvas.Height, originY + height);
        if (columnStart >= columnEnd || rowStart >= rowEnd || width <= 0 || height <= 0)
        {
            return;
        }

        budget.Spend((columnEnd - columnStart) * (rowEnd - rowStart));
        double radiusX = width / 2.0;
        double radiusY = height / 2.0;
        double innerX = radiusX - shape.Thickness;
        double innerY = radiusY - shape.Thickness;
        bool filled = innerX <= 0 || innerY <= 0;

        for (long row = rowStart; row < rowEnd; row++)
        {
            double dy = (row - originY) + 0.5 - radiusY;
            for (long column = columnStart; column < columnEnd; column++)
            {
                double dx = (column - originX) + 0.5 - radiusX;
                double outer = ((dx * dx) / (radiusX * radiusX)) + ((dy * dy) / (radiusY * radiusY));
                if (outer > 1.0)
                {
                    continue;
                }

                if (!filled && ((dx * dx) / (innerX * innerX)) + ((dy * dy) / (innerY * innerY)) <= 1.0)
                {
                    continue;
                }

                canvas.Plot(column, row, effective);
            }
        }
    }

    private void PaintDiagonal(ShapeSpec shape, long originX, long originY, DrawMode mode)
    {
        long width = shape.Width;
        long height = shape.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        long firstRow = Math.Max(0, -originY);
        long lastRow = Math.Min(height, canvas.Height - originY);
        for (long row = firstRow; row < lastRow; row++)
        {
            long near;
            long far;
            if (shape.Kind == ShapeKind.DiagonalRight)
            {
                near = width * (height - 1 - row) / height;
                far = width * (height - row) / height;
            }
            else
            {
                near = width * row / height;
                far = width * (row + 1) / height;
            }

            long start = Math.Min(near, far);
            long end = Math.Max(near, far) + shape.Thickness;
            canvas.FillRect(originX + start, originY + row, Math.Max(1, end - start), 1, mode);
        }
    }

    private void PaintRecall(FieldState field, RecallSpec recall, long x, long y, DrawMode mode)
    {
        if (!stored.TryGetGraphic(recall.Name, out MonoMask? mask))
        {
            warn(WarningKind.MissingStoredObject, recall.Command, recall.Position, "no graphic named " + recall.Name + " is stored");
            return;
        }

        int magnificationX = Math.Clamp(recall.MagnificationX, 1, 10);
        int magnificationY = Math.Clamp(recall.MagnificationY, 1, 10);
        long extent = (long)mask.Height * magnificationY;
        var space = new LocalSpace(canvas, x, y, 0, field.UseTypeset ? extent : 0, Rotation.None);
        budget.Spend((long)mask.Width * mask.Height / 4);

        for (int row = 0; row < mask.Height; row++)
        {
            int column = 0;
            while (column < mask.Width)
            {
                if (!mask.Get(column, row))
                {
                    column++;
                    continue;
                }

                int runStart = column;
                while (column < mask.Width && mask.Get(column, row))
                {
                    column++;
                }

                space.FillRect((long)runStart * magnificationX, (long)row * magnificationY, (long)(column - runStart) * magnificationX, magnificationY, mode);
            }
        }
    }

    private void PaintSymbol(FieldState field, SymbolSpec symbol, string text, long x, long y, DrawMode mode)
    {
        string mapped = SymbolFont.ExpandSymbols(text.AsSpan(0, 1));
        if (mapped.Length == 0)
        {
            warn(WarningKind.InvalidData, "^GS", symbol.Position, "unknown symbol character");
            return;
        }

        char code = char.ToUpperInvariant(text[0]);
        if (code == 'D' || code == 'E')
        {
            warn(WarningKind.InvalidData, "^GS", symbol.Position, "the " + (code == 'D' ? "UL" : "CSA") + " approval symbol is approximated with text");
        }

        var proxy = new FieldState
        {
            FontName = '0',
            FontHeight = symbol.Height,
            FontWidth = symbol.Width,
            FontOrientation = symbol.Orientation,
            UseTypeset = field.UseTypeset,
            Justification = field.Justification,
        };
        PaintText(proxy, mapped, x, y, mode);
    }
}
