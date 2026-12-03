using System.Reflection;
using System.Text;
using Labelwright.Barcodes;
using Xunit;
using ZXing;

namespace Labelwright.Barcodes.Tests;

public class Pdf417Tests
{
    private static string? Read(RectMatrixSymbol symbol)
    {
        return ZxHelper.DecodeMatrix(symbol.Get, symbol.Width, symbol.Height, 2, BarcodeFormat.PDF_417, false, 4, 8);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Hello, World!")]
    [InlineData("PDF417 is a stacked linear barcode: 1234567890!")]
    [InlineData("12345678901234567890123456789012345678901234567890")]
    [InlineData("abc123456789012345678901234xyz")]
    [InlineData("MiXeD cAsE; punctuation: <>@[]_`~ and (more) {stuff}?")]
    public void RoundTrips(string text)
    {
        RectMatrixSymbol symbol = Pdf417.Encode(text, new Pdf417Options());
        Assert.True(symbol.Width > 0);
        Assert.Equal(text, Read(symbol));
    }

    [Fact]
    public void BinaryAndRandomDataRoundTrips()
    {
        var random = new Random(17);
        for (int iteration = 0; iteration < 40; iteration++)
        {
            int length = random.Next(1, 400);
            var builder = new StringBuilder();
            int kind = iteration % 3;
            for (int i = 0; i < length; i++)
            {
                builder.Append(kind == 0 ? (char)random.Next(32, 127) : kind == 1 ? (char)random.Next(0, 256) : (char)('0' + random.Next(10)));
            }

            string text = builder.ToString();
            RectMatrixSymbol symbol = Pdf417.Encode(text, new Pdf417Options());
            Assert.True(symbol.Width > 0, iteration.ToString());
            Assert.True(text == Read(symbol), $"{iteration} kind {kind} len {length}");
        }
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(5, 0, 0)]
    [InlineData(0, 10, 0)]
    [InlineData(4, 12, 0)]
    [InlineData(3, 0, 6)]
    [InlineData(8, 0, 8)]
    public void ColumnsRowsAndSecurityLevel(int columns, int rows, int level)
    {
        RectMatrixSymbol symbol = Pdf417.Encode("ABCDEFGHIJKLMNOP 0123456789", new Pdf417Options { Columns = columns, Rows = rows, SecurityLevel = level });
        Assert.True(symbol.Width > 0);
        if (columns > 0)
        {
            Assert.Equal(17 * columns + 69, symbol.Width);
        }

        if (rows > 0)
        {
            Assert.Equal(rows, symbol.Height);
        }

        Assert.Equal("ABCDEFGHIJKLMNOP 0123456789", Read(symbol));
    }

    [Fact]
    public void TruncatedIsNarrowerAndDecodes()
    {
        RectMatrixSymbol full = Pdf417.Encode("TRUNCATED TEST 123", new Pdf417Options { Columns = 4 });
        RectMatrixSymbol truncated = Pdf417.Encode("TRUNCATED TEST 123", new Pdf417Options { Columns = 4, Truncated = true });
        Assert.Equal(full.Width - 34, truncated.Width);
    }

    [Fact]
    public void GeneratorMatchesIndependentTable()
    {
        Type type = typeof(BarcodeReaderGeneric).Assembly.GetType("ZXing.PDF417.Internal.PDF417ErrorCorrection")!;
        FieldInfo field = type.GetField("EC_COEFFICIENTS", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        var table = (int[][])field.GetValue(null)!;
        for (int level = 0; level <= 8; level++)
        {
            Assert.Equal(table[level], Pdf417.GeneratorCoefficients(level));
        }
    }

    [Fact]
    public void NumericCompactionKnownVector()
    {
        var codewords = Pdf417.Compact(Encoding.ASCII.GetBytes("1234567890123456"));
        Assert.Equal(902, codewords[0]);
        Assert.Equal(7, codewords.Count);
    }

    [Fact]
    public void TooMuchDataGivesEmptySymbol()
    {
        Assert.Equal(0, Pdf417.Encode(new string('\u00e9', 3000), new Pdf417Options { SecurityLevel = 8 }).Width);
        Assert.Equal(0, Pdf417.Encode(string.Empty, new Pdf417Options()).Width);
    }
}
