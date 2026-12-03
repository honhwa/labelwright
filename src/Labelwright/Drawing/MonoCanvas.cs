using System;

namespace Labelwright.Drawing;

internal sealed class MonoCanvas
{
    private readonly WorkBudget budget;

    public MonoCanvas(int width, int height, WorkBudget budget)
    {
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Width = width;
        Height = height;
        Stride = (width + 7) / 8;
        this.budget = budget;
        long byteCount = (long)Stride * height;
        budget.Spend(byteCount);
        Bits = new byte[checked((int)byteCount)];
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    public byte[] Bits { get; }

    public bool GetPixel(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return false;
        }

        return (Bits[(y * Stride) + (x >> 3)] & (0x80 >> (x & 7))) != 0;
    }

    public void SetPixel(int x, int y)
    {
        Plot(x, y, DrawMode.Set);
    }

    public void ClearPixel(int x, int y)
    {
        Plot(x, y, DrawMode.Clear);
    }

    public void XorPixel(int x, int y)
    {
        Plot(x, y, DrawMode.Xor);
    }

    public void Plot(long x, long y, DrawMode mode)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return;
        }

        int index = (int)((y * Stride) + (x >> 3));
        byte mask = (byte)(0x80 >> (int)(x & 7));
        ApplyMask(index, mask, mode);
    }

    public void FillRect(long x, long y, long width, long height, DrawMode mode)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        long left = Math.Max(x, 0);
        long top = Math.Max(y, 0);
        long right = Math.Min(x + width, Width);
        long bottom = Math.Min(y + height, Height);
        if (left >= right || top >= bottom)
        {
            return;
        }

        int firstByte = (int)(left >> 3);
        int lastByte = (int)((right - 1) >> 3);
        byte firstMask = (byte)(0xFF >> (int)(left & 7));
        byte lastMask = (byte)(0xFF << (int)(7 - ((right - 1) & 7)));
        budget.Spend((bottom - top) * (lastByte - firstByte + 2L));

        for (long row = top; row < bottom; row++)
        {
            int rowStart = (int)(row * Stride);
            if (firstByte == lastByte)
            {
                ApplyMask(rowStart + firstByte, (byte)(firstMask & lastMask), mode);
                continue;
            }

            ApplyMask(rowStart + firstByte, firstMask, mode);
            ApplyRun(rowStart + firstByte + 1, lastByte - firstByte - 1, mode);
            ApplyMask(rowStart + lastByte, lastMask, mode);
        }
    }

    public void Line(long x0, long y0, long x1, long y1, DrawMode mode)
    {
        if (y0 == y1)
        {
            FillRect(Math.Min(x0, x1), y0, Math.Abs(x1 - x0) + 1, 1, mode);
            return;
        }

        if (x0 == x1)
        {
            FillRect(x0, Math.Min(y0, y1), 1, Math.Abs(y1 - y0) + 1, mode);
            return;
        }

        if (!TryClipLine(ref x0, ref y0, ref x1, ref y1))
        {
            return;
        }

        long dx = Math.Abs(x1 - x0);
        long dy = -Math.Abs(y1 - y0);
        long stepX = x0 < x1 ? 1 : -1;
        long stepY = y0 < y1 ? 1 : -1;
        long error = dx + dy;
        budget.Spend(Math.Max(dx, -dy) + 1);

        while (true)
        {
            Plot(x0, y0, mode);
            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            long doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += stepX;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += stepY;
            }
        }
    }

    public void Blit(MonoMask mask, long destinationX, long destinationY, Rotation rotation, DrawMode mode)
    {
        if (!mask.IsUsable)
        {
            return;
        }

        bool swapped = rotation == Rotation.Clockwise90 || rotation == Rotation.Clockwise270;
        long outputWidth = swapped ? mask.Height : mask.Width;
        long outputHeight = swapped ? mask.Width : mask.Height;
        long columnStart = Math.Max(0, -destinationX);
        long columnEnd = Math.Min(outputWidth, Width - destinationX);
        long rowStart = Math.Max(0, -destinationY);
        long rowEnd = Math.Min(outputHeight, Height - destinationY);
        if (columnStart >= columnEnd || rowStart >= rowEnd)
        {
            return;
        }

        budget.Spend(((columnEnd - columnStart) * (rowEnd - rowStart) / 2) + 1);

        for (long outputRow = rowStart; outputRow < rowEnd; outputRow++)
        {
            for (long outputColumn = columnStart; outputColumn < columnEnd; outputColumn++)
            {
                int sourceX;
                int sourceY;
                switch (rotation)
                {
                    case Rotation.Clockwise90:
                        sourceX = (int)outputRow;
                        sourceY = (int)(mask.Height - 1 - outputColumn);
                        break;
                    case Rotation.Rotate180:
                        sourceX = (int)(mask.Width - 1 - outputColumn);
                        sourceY = (int)(mask.Height - 1 - outputRow);
                        break;
                    case Rotation.Clockwise270:
                        sourceX = (int)(mask.Width - 1 - outputRow);
                        sourceY = (int)outputColumn;
                        break;
                    default:
                        sourceX = (int)outputColumn;
                        sourceY = (int)outputRow;
                        break;
                }

                if (mask.Get(sourceX, sourceY))
                {
                    Plot(destinationX + outputColumn, destinationY + outputRow, mode);
                }
            }
        }
    }

    public MonoCanvas Mirrored()
    {
        var result = new MonoCanvas(Width, Height, budget);
        budget.Spend((long)Width * Height / 8);
        for (int y = 0; y < Height; y++)
        {
            int rowStart = y * Stride;
            for (int byteIndex = 0; byteIndex < Stride; byteIndex++)
            {
                byte value = Bits[rowStart + byteIndex];
                if (value == 0)
                {
                    continue;
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((value & (0x80 >> bit)) == 0)
                    {
                        continue;
                    }

                    int x = (byteIndex * 8) + bit;
                    if (x < Width)
                    {
                        result.Plot(Width - 1 - x, y, DrawMode.Set);
                    }
                }
            }
        }

        return result;
    }

    public MonoCanvas Rotated180()
    {
        var result = new MonoCanvas(Width, Height, budget);
        budget.Spend((long)Width * Height / 8);
        for (int y = 0; y < Height; y++)
        {
            int rowStart = y * Stride;
            for (int byteIndex = 0; byteIndex < Stride; byteIndex++)
            {
                byte value = Bits[rowStart + byteIndex];
                if (value == 0)
                {
                    continue;
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((value & (0x80 >> bit)) == 0)
                    {
                        continue;
                    }

                    int x = (byteIndex * 8) + bit;
                    if (x < Width)
                    {
                        result.Plot(Width - 1 - x, Height - 1 - y, DrawMode.Set);
                    }
                }
            }
        }

        return result;
    }

    private void ApplyMask(int index, byte mask, DrawMode mode)
    {
        switch (mode)
        {
            case DrawMode.Set:
                Bits[index] |= mask;
                break;
            case DrawMode.Clear:
                Bits[index] &= (byte)~mask;
                break;
            default:
                Bits[index] ^= mask;
                break;
        }
    }

    private void ApplyRun(int index, int count, DrawMode mode)
    {
        if (count <= 0)
        {
            return;
        }

        Span<byte> span = Bits.AsSpan(index, count);
        switch (mode)
        {
            case DrawMode.Set:
                span.Fill(0xFF);
                break;
            case DrawMode.Clear:
                span.Clear();
                break;
            default:
                for (int i = 0; i < span.Length; i++)
                {
                    span[i] ^= 0xFF;
                }

                break;
        }
    }

    private bool TryClipLine(ref long x0, ref long y0, ref long x1, ref long y1)
    {
        double startX = x0;
        double startY = y0;
        double deltaX = (double)x1 - x0;
        double deltaY = (double)y1 - y0;
        double enter = 0;
        double leave = 1;
        double[] p = { -deltaX, deltaX, -deltaY, deltaY };
        double[] q = { startX, Width - 1 - startX, startY, Height - 1 - startY };

        for (int side = 0; side < 4; side++)
        {
            if (p[side] == 0)
            {
                if (q[side] < 0)
                {
                    return false;
                }

                continue;
            }

            double ratio = q[side] / p[side];
            if (p[side] < 0)
            {
                if (ratio > leave)
                {
                    return false;
                }

                enter = Math.Max(enter, ratio);
            }
            else
            {
                if (ratio < enter)
                {
                    return false;
                }

                leave = Math.Min(leave, ratio);
            }
        }

        long newX0 = (long)Math.Round(startX + (enter * deltaX));
        long newY0 = (long)Math.Round(startY + (enter * deltaY));
        long newX1 = (long)Math.Round(startX + (leave * deltaX));
        long newY1 = (long)Math.Round(startY + (leave * deltaY));
        x0 = newX0;
        y0 = newY0;
        x1 = newX1;
        y1 = newY1;
        return true;
    }
}
