using System;
using System.IO;
using Labelwright.Drawing;

namespace Labelwright;

public sealed class LabelImage
{
    private readonly byte[] bits;
    private readonly int dotsPerMillimetre;

    internal LabelImage(int width, int height, byte[] bits, int dotsPerMillimetre)
    {
        Width = width;
        Height = height;
        Stride = (width + 7) / 8;
        this.bits = bits;
        this.dotsPerMillimetre = dotsPerMillimetre;
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    public ReadOnlyMemory<byte> Bits => bits;

    public bool IsBlack(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return false;
        }

        return (bits[(y * Stride) + (x >> 3)] & (0x80 >> (x & 7))) != 0;
    }

    public byte[] ToPng()
    {
        using var stream = new MemoryStream();
        WritePng(stream);
        return stream.ToArray();
    }

    public void WritePng(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        byte[] png = PngEncoder.Encode(Width, Height, Stride, bits, dotsPerMillimetre);
        destination.Write(png, 0, png.Length);
    }
}
