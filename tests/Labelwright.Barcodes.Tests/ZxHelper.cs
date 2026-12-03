using Labelwright.Barcodes;
using ZXing;
using ZXing.Common;

namespace Labelwright.Barcodes.Tests;

internal static class ZxHelper
{
    public static string? DecodeLinear(LinearSymbol symbol, BarcodeFormat format, int quiet = 12, int height = 60, bool tryInverted = false)
    {
        int unit = 3;
        int width = (symbol.TotalWidth + quiet * 2) * unit;
        var pixels = new byte[width * height];
        Array.Fill(pixels, (byte)255);
        int x = quiet * unit;
        for (int i = 0; i < symbol.Runs.Length; i++)
        {
            int run = symbol.Runs[i] * unit;
            if (i % 2 == 0)
            {
                for (int dx = 0; dx < run; dx++)
                {
                    for (int y = 0; y < height; y++)
                    {
                        pixels[y * width + x + dx] = 0;
                    }
                }
            }

            x += run;
        }

        return Decode(pixels, width, height, new[] { format }, false, tryInverted);
    }

    public static string? DecodeMatrix(Func<int, int, bool> dark, int moduleWidth, int moduleHeight, int scale, BarcodeFormat format, bool pure = false, int quiet = 4, int verticalScale = 0)
    {
        int yScale = verticalScale > 0 ? verticalScale : scale;
        int width = (moduleWidth + quiet * 2) * scale;
        int height = (moduleHeight + quiet * 2) * yScale;
        var pixels = new byte[width * height];
        Array.Fill(pixels, (byte)255);
        for (int y = 0; y < moduleHeight; y++)
        {
            for (int x = 0; x < moduleWidth; x++)
            {
                if (!dark(x, y))
                {
                    continue;
                }

                for (int dy = 0; dy < yScale; dy++)
                {
                    for (int dx = 0; dx < scale; dx++)
                    {
                        pixels[((y + quiet) * yScale + dy) * width + (x + quiet) * scale + dx] = 0;
                    }
                }
            }
        }

        return Decode(pixels, width, height, new[] { format }, pure, false);
    }

    public static string Bits(LinearSymbol symbol, int moduleWidth = 1)
    {
        return Labelwright.Barcodes.Tests.LinearDecoders.RunsToBits(symbol.Runs, moduleWidth);
    }

    public static string WriterBits(ZXing.Common.BitMatrix matrix)
    {
        var builder = new System.Text.StringBuilder();
        for (int x = 0; x < matrix.Width; x++)
        {
            builder.Append(matrix[x, 0] ? '1' : '0');
        }

        return builder.ToString().Trim('0');
    }

    private static string? Decode(byte[] pixels, int width, int height, BarcodeFormat[] formats, bool pure, bool inverted)
    {
        var source = new RGBLuminanceSource(pixels, width, height, RGBLuminanceSource.BitmapFormat.Gray8);
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = false,
            Options = new DecodingOptions { TryHarder = true, CharacterSet = "ISO-8859-1", PossibleFormats = formats, PureBarcode = pure, TryInverted = inverted },
        };
        Result? result = reader.Decode(source);
        return result?.Text;
    }
}
