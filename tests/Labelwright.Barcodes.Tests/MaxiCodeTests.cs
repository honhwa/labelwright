using Labelwright.Barcodes;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Labelwright.Barcodes.Tests;

public class MaxiCodeTests
{
    private static string? Read(HexGridSymbol symbol)
    {
        const int pitch = 6;
        const int height = 6;
        int width = 30 * pitch;
        int totalHeight = 33 * height;
        var pixels = new byte[(width + 16) * (totalHeight + 16)];
        int stride = width + 16;
        Array.Fill(pixels, (byte)255);
        for (int row = 0; row < 33; row++)
        {
            for (int column = 0; column < 30; column++)
            {
                if (!symbol.Get(row, column))
                {
                    continue;
                }

                int startX = 8 + column * pitch + (row % 2 == 1 ? pitch / 2 : 0);
                for (int dy = 0; dy < height; dy++)
                {
                    for (int dx = 0; dx < pitch; dx++)
                    {
                        pixels[(8 + row * height + dy) * stride + startX + dx] = 0;
                    }
                }
            }
        }

        pixels[8 * stride + 8] = 0;
        pixels[(8 + totalHeight - 1) * stride + 8 + width - 1] = 0;
        var source = new RGBLuminanceSource(pixels, stride, totalHeight + 16, RGBLuminanceSource.BitmapFormat.Gray8);
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = false,
            Options = new DecodingOptions { TryHarder = true, PureBarcode = true, PossibleFormats = new[] { BarcodeFormat.MAXICODE } },
        };
        return reader.Decode(source)?.Text;
    }

    [Theory]
    [InlineData(4, "HELLO WORLD")]
    [InlineData(4, "Mixed Case 123 text, with punctuation!")]
    [InlineData(5, "ENHANCED ERROR CORRECTION")]
    public void StandardModesRoundTrip(int mode, string text)
    {
        HexGridSymbol symbol = MaxiCode.Encode(text, mode);
        Assert.Equal(33, symbol.Rows);
        string? decoded = Read(symbol);
        Assert.NotNull(decoded);
        Assert.Equal(text, decoded);
    }

    [Fact]
    public void ReaderProgrammingModeProducesSymbol()
    {
        HexGridSymbol symbol = MaxiCode.Encode("READER PROGRAMMING 12345", 6);
        Assert.Equal(33, symbol.Rows);
        Assert.Equal(6, symbol.Mode);
    }

    [Fact]
    public void UpsStructuredCarrierMessageRoundTrips()
    {
        string message = "[)>\u001e01\u001d96152382802\u001d840\u001d001\u001d1Z00004951\u001dUPSN\u001d06X610\u001d159\u001d1234567\u001d1/1\u001d\u001d\u001dY\u001d634 ALPHA DR\u001dPITTSBURGH\u001dPA\u001e\u0004";
        HexGridSymbol symbol = MaxiCode.Encode(message, 2);
        Assert.Equal(33, symbol.Rows);
        Assert.Equal(2, symbol.Mode);
        string? decoded = Read(symbol);
        Assert.NotNull(decoded);
        Assert.Equal(message, decoded);
    }

    [Fact]
    public void AlphanumericPostalCodeUsesMode3()
    {
        string message = "[)>\u001e01\u001d96B10500\u001d056\u001d999\u001dTEST DATA";
        HexGridSymbol symbol = MaxiCode.Encode(message, 3);
        Assert.Equal(3, symbol.Mode);
        string? decoded = Read(symbol);
        Assert.NotNull(decoded);
        Assert.Equal(message, decoded);
    }

    [Fact]
    public void RejectsBadInput()
    {
        Assert.Equal(0, MaxiCode.Encode("HELLO", 2).Rows);
        Assert.Equal(0, MaxiCode.Encode(string.Empty, 4).Rows);
        Assert.Equal(0, MaxiCode.Encode("X", 7).Rows);
        Assert.Equal(0, MaxiCode.Encode(new string('A', 200), 4).Rows);
    }
}
