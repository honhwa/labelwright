using System;
using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class PngEncoderTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 8)]
    [InlineData(13, 7)]
    [InlineData(812, 1218)]
    [InlineData(17, 300)]
    public void RoundTripsEveryPixel(int width, int height)
    {
        var canvas = new MonoCanvas(width, height, new WorkBudget(long.MaxValue / 2));
        var random = new Random(width * 31 + height);
        for (int i = 0; i < width * height / 3; i++)
        {
            canvas.SetPixel(random.Next(width), random.Next(height));
        }

        DecodedPng decoded = PngReader.Decode(PngEncoder.Encode(canvas, 8));

        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        Assert.Equal(1, decoded.BitDepth);
        Assert.Equal(0, decoded.ColorType);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Assert.Equal(canvas.GetPixel(x, y), decoded.IsBlack(x, y));
            }
        }
    }

    [Fact]
    public void BlankLabelIsAllWhite()
    {
        var canvas = new MonoCanvas(812, 1218, new WorkBudget(long.MaxValue / 2));
        byte[] png = PngEncoder.Encode(canvas, 8);
        DecodedPng decoded = PngReader.Decode(png);
        Assert.All(decoded.Rows, value => Assert.Equal(0xFF, value));
        Assert.True(png.Length < 2_000);
    }

    [Fact]
    public void ResolutionIsStoredInPixelsPerMetre()
    {
        var canvas = new MonoCanvas(8, 8, new WorkBudget(long.MaxValue / 2));
        Assert.Equal(8000, PngReader.Decode(PngEncoder.Encode(canvas, 8)).PixelsPerMetre);
        Assert.Equal(12000, PngReader.Decode(PngEncoder.Encode(canvas, 12)).PixelsPerMetre);
    }

    [Fact]
    public void Crc32MatchesKnownVector()
    {
        byte[] data = System.Text.Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(0xCBF43926u, Crc32.Compute(data, ReadOnlySpan<byte>.Empty));
        Assert.Equal(0xCBF43926u, Crc32.Compute(data.AsSpan(0, 4), data.AsSpan(4)));
    }
}
