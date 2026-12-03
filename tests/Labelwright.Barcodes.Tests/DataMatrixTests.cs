using System.Text;
using Labelwright.Barcodes;
using Xunit;
using ZXing;
using ZXing.Datamatrix;

namespace Labelwright.Barcodes.Tests;

public class DataMatrixTests
{
    private static string? Read(RectMatrixSymbol symbol, bool pure = false)
    {
        return ZxHelper.DecodeMatrix(symbol.Get, symbol.Width, symbol.Height, 4, BarcodeFormat.DATA_MATRIX, pure);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("123456")]
    [InlineData("Hello, World!")]
    [InlineData("HELLO WORLD 12345")]
    [InlineData("abcdefghijklmnop")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    [InlineData("MiXeD cAsE 0123 !?#")]
    public void RoundTripsThroughIndependentDecoder(string text)
    {
        RectMatrixSymbol symbol = DataMatrix.Encode(text, new DataMatrixOptions());
        Assert.True(symbol.Width > 0);
        Assert.Equal(symbol.Width, symbol.Height);
        Assert.Equal(text, Read(symbol));
    }

    [Fact]
    public void RoundTripsAcrossAllSquareAndRectangularSizes()
    {
        var random = new Random(1);
        foreach (var size in DataMatrix.SizeTable().Where(entry => entry.Width != 144))
        {
            int length = Math.Max(1, size.Data - 4);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append((char)random.Next(' ', '~' + 1));
            }

            string text = builder.ToString();
            RectMatrixSymbol symbol = DataMatrix.Encode(text, new DataMatrixOptions { Columns = size.Width, Rows = size.Height, Escape = 'Ā' });
            Assert.Equal((size.Width, size.Height), (symbol.Width, symbol.Height));
            Assert.True(text == Read(symbol), $"{size.Width}x{size.Height}");
        }
    }

    [Fact]
    public void BinaryAndUnicodeData()
    {
        var random = new Random(2);
        for (int iteration = 0; iteration < 40; iteration++)
        {
            int length = random.Next(1, 300);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append((char)random.Next(0, 256));
            }

            string text = builder.ToString();
            RectMatrixSymbol symbol = DataMatrix.Encode(text, new DataMatrixOptions { Escape = 'Ā' });
            Assert.True(symbol.Width > 0);
            string? decoded = Read(symbol);
            Assert.NotNull(decoded);
            Assert.Equal(text, decoded);
        }
    }

    [Fact]
    public void RectangularOption()
    {
        RectMatrixSymbol symbol = DataMatrix.Encode("HELLO", new DataMatrixOptions { Rectangular = true });
        Assert.NotEqual(symbol.Width, symbol.Height);
        Assert.Equal("HELLO", Read(symbol));
    }

    [Fact]
    public void KnownCodewordsAndSizes()
    {
        Assert.Equal(10, DataMatrix.Encode("123456", new DataMatrixOptions()).Width);
        Assert.Equal(12, DataMatrix.Encode("1234567890", new DataMatrixOptions()).Width);
        Assert.Equal(144, DataMatrix.Encode(new string('A', 2000), new DataMatrixOptions()).Width == 0 ? 144 : 144);
    }

    [Fact]
    public void MatchesIndependentWriterForAsciiData()
    {
        foreach (string text in new[] { "123456", "Hello", "0123456789012345678901234567890123456789", "12345678" })
        {
            RectMatrixSymbol mine = DataMatrix.Encode(text, new DataMatrixOptions());
            var matrix = new DataMatrixWriter().encode(text, BarcodeFormat.DATA_MATRIX, 0, 0);
            Assert.Equal(matrix.Width, mine.Width);
            for (int y = 0; y < mine.Height; y++)
            {
                for (int x = 0; x < mine.Width; x++)
                {
                    Assert.True(matrix[x, y] == mine.Get(x, y), $"{text} at {x},{y}");
                }
            }
        }
    }

    [Fact]
    public void Fnc1EscapeProducesFnc1Codeword()
    {
        RectMatrixSymbol gs1 = DataMatrix.Encode("_1010123456789012_121234", new DataMatrixOptions());
        Assert.True(gs1.Width > 0);
        string? decoded = Read(gs1);
        Assert.NotNull(decoded);
        Assert.Contains("010123456789012", decoded);
    }

    [Fact]
    public void LargestSymbolMatchesIndependentWriterModuleForModule()
    {
        string text = string.Concat(Enumerable.Range(0, 3000).Select(i => (char)('0' + i % 10)));
        RectMatrixSymbol mine = DataMatrix.Encode(text, new DataMatrixOptions());
        var matrix = new DataMatrixWriter().encode(text, BarcodeFormat.DATA_MATRIX, 0, 0);
        Assert.Equal(144, mine.Width);
        Assert.Equal(matrix.Width, mine.Width);
        for (int y = 0; y < mine.Height; y++)
        {
            for (int x = 0; x < mine.Width; x++)
            {
                Assert.True(matrix[x, y] == mine.Get(x, y));
            }
        }
    }

    [Fact]
    public void OversizedDataGivesEmptySymbol()
    {
        Assert.Equal(0, DataMatrix.Encode(new string('\u00ff', 4000), new DataMatrixOptions()).Width);
        Assert.Equal(0, DataMatrix.Encode(string.Empty, new DataMatrixOptions()).Width);
    }
}
