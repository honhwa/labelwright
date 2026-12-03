using System;

namespace Labelwright.Drawing;

internal sealed class MonoMask
{
    public MonoMask(int width, int height, byte[] bits, int baseline = 0)
    {
        Width = width;
        Height = height;
        Bits = bits;
        Baseline = baseline;
    }

    public int Width { get; }

    public int Height { get; }

    public int Baseline { get; }

    public byte[] Bits { get; }

    public int Stride => (Width + 7) / 8;

    public bool IsUsable
    {
        get
        {
            if (Width <= 0 || Height <= 0 || Bits is null)
            {
                return false;
            }

            return (long)Stride * Height <= Bits.Length;
        }
    }

    public static MonoMask Create(int width, int height, int baseline = 0)
    {
        if (width < 0 || height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        int stride = (width + 7) / 8;
        return new MonoMask(width, height, new byte[checked(stride * height)], baseline);
    }

    public bool Get(int x, int y)
    {
        return (Bits[(y * Stride) + (x >> 3)] & (0x80 >> (x & 7))) != 0;
    }

    public void Set(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return;
        }

        Bits[(y * Stride) + (x >> 3)] |= (byte)(0x80 >> (x & 7));
    }

    public void FillRect(int x, int y, int width, int height)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                Set(column, row);
            }
        }
    }
}
