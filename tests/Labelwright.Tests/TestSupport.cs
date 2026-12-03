using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using Labelwright.Drawing;
using Labelwright.Engines;
using Xunit;

namespace Labelwright.Tests;

internal static class TestSupport
{
    public static string Label(string body, int width = 100, int height = 100)
    {
        return $"^XA^PW{width}^LL{height}{body}^XZ";
    }

    public static MonoCanvas Render(string zpl, RenderOptions? options = null, FakeTextEngine? text = null, FakeBarcodeEngine? barcodes = null, IBarcodeEngine? engine = null)
    {
        var canvases = ZplRenderer.RenderCanvases(zpl, options, text ?? new FakeTextEngine(), engine ?? barcodes ?? new FakeBarcodeEngine());
        Assert.Single(canvases);
        return canvases[0];
    }

    public static void AssertBlack(MonoCanvas canvas, int x, int y)
    {
        Assert.True(canvas.GetPixel(x, y), $"expected black at {x},{y}");
    }

    public static void AssertWhite(MonoCanvas canvas, int x, int y)
    {
        Assert.False(canvas.GetPixel(x, y), $"expected white at {x},{y}");
    }

    public static int CountBlack(MonoCanvas canvas)
    {
        int count = 0;
        for (int y = 0; y < canvas.Height; y++)
        {
            for (int x = 0; x < canvas.Width; x++)
            {
                if (canvas.GetPixel(x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }
}

internal sealed class DecodedPng
{
    public int Width { get; init; }

    public int Height { get; init; }

    public int BitDepth { get; init; }

    public int ColorType { get; init; }

    public int PixelsPerMetre { get; init; }

    public byte[] Rows { get; init; } = Array.Empty<byte>();

    public int Stride => (Width + 7) / 8;

    public bool IsBlack(int x, int y)
    {
        return ((Rows[(y * Stride) + (x / 8)] >> (7 - (x % 8))) & 1) == 0;
    }
}

internal static class PngReader
{
    public static DecodedPng Decode(byte[] png)
    {
        byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        Assert.True(png.AsSpan(0, 8).SequenceEqual(signature));

        int position = 8;
        int width = 0;
        int height = 0;
        int depth = 0;
        int colorType = -1;
        int pixelsPerMetre = 0;
        var idat = new MemoryStream();
        bool ended = false;

        while (position < png.Length)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(position));
            string type = Encoding.ASCII.GetString(png, position + 4, 4);
            ReadOnlySpan<byte> data = png.AsSpan(position + 8, (int)length);
            uint expected = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(position + 8 + (int)length));
            Assert.Equal(expected, ReferenceCrc(png.AsSpan(position + 4, 4 + (int)length)));

            switch (type)
            {
                case "IHDR":
                    width = (int)BinaryPrimitives.ReadUInt32BigEndian(data);
                    height = (int)BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4));
                    depth = data[8];
                    colorType = data[9];
                    Assert.Equal(0, data[10]);
                    Assert.Equal(0, data[11]);
                    Assert.Equal(0, data[12]);
                    break;
                case "pHYs":
                    pixelsPerMetre = (int)BinaryPrimitives.ReadUInt32BigEndian(data);
                    break;
                case "IDAT":
                    idat.Write(data);
                    break;
                case "IEND":
                    ended = true;
                    break;
            }

            position += 12 + (int)length;
        }

        Assert.True(ended);
        Assert.Equal(png.Length, position);

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        byte[] scanlines = raw.ToArray();

        int stride = (width + 7) / 8;
        Assert.Equal((stride + 1) * height, scanlines.Length);
        var rows = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            Assert.Equal(0, scanlines[y * (stride + 1)]);
            Array.Copy(scanlines, (y * (stride + 1)) + 1, rows, y * stride, stride);
        }

        return new DecodedPng
        {
            Width = width,
            Height = height,
            BitDepth = depth,
            ColorType = colorType,
            PixelsPerMetre = pixelsPerMetre,
            Rows = rows,
        };
    }

    private static uint ReferenceCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte item in data)
        {
            crc ^= item;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }
}
