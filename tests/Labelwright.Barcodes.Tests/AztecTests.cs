using System.Text;
using Labelwright.Barcodes;
using Xunit;
using ZXing;
using ZXing.Aztec;
using ZXing.Common;

namespace Labelwright.Barcodes.Tests;

public class AztecTests
{
    private static string? Read(RectMatrixSymbol symbol)
    {
        return ZxHelper.DecodeMatrix(symbol.Get, symbol.Width, symbol.Height, 4, BarcodeFormat.AZTEC);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Hello World")]
    [InlineData("hello world")]
    [InlineData("0123456789")]
    [InlineData("Aztec Code 2024-12-03! (test) #1")]
    [InlineData("a,b.c;d:e")]
    [InlineData("MiXeD 123 abc DEF 456 !?")]
    public void RoundTrips(string text)
    {
        RectMatrixSymbol symbol = Aztec.Encode(text, new AztecOptions());
        Assert.True(symbol.Width > 0);
        Assert.Equal(text, Read(symbol));
    }

    [Fact]
    public void RandomBinaryAndLongDataRoundTrips()
    {
        var random = new Random(8);
        foreach (int length in new[] { 1, 5, 20, 60, 150, 400, 900, 1500 })
        {
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append((char)random.Next(32, 127));
            }

            string text = builder.ToString();
            RectMatrixSymbol symbol = Aztec.Encode(text, new AztecOptions());
            Assert.True(symbol.Width > 0, length.ToString());
            Assert.True(text == Read(symbol), length.ToString());
        }

        for (int iteration = 0; iteration < 30; iteration++)
        {
            int length = random.Next(1, 200);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append((char)random.Next(0, 256));
            }

            string text = builder.ToString();
            RectMatrixSymbol symbol = Aztec.Encode(text, new AztecOptions());
            Assert.True(symbol.Width > 0);
            Assert.True(text == Read(symbol), iteration.ToString());
        }
    }

    [Fact]
    public void ExplicitLayersAndErrorCorrection()
    {
        RectMatrixSymbol compact = Aztec.Encode("HELLO", new AztecOptions { ErrorControl = 101 });
        Assert.Equal(15, compact.Width);
        Assert.Equal("HELLO", Read(compact));
        RectMatrixSymbol full = Aztec.Encode("HELLO", new AztecOptions { ErrorControl = 203 });
        Assert.Equal(14 + 12 + 1, full.Width);
        Assert.Equal("HELLO", Read(full));
        RectMatrixSymbol highEcc = Aztec.Encode("HELLO WORLD", new AztecOptions { ErrorControl = 60 });
        RectMatrixSymbol lowEcc = Aztec.Encode("HELLO WORLD", new AztecOptions { ErrorControl = 5 });
        Assert.True(highEcc.Width >= lowEcc.Width);
        Assert.Equal("HELLO WORLD", Read(highEcc));
    }

    [Fact]
    public void LayoutMatchesIndependentWriterForPlainUppercase()
    {
        foreach (string text in new[] { "HELLO", "ABCDEFGHIJ" })
        {
            AztecWriter writer = new AztecWriter();
            BitMatrix reference = writer.encode(text, BarcodeFormat.AZTEC, 0, 0, new Dictionary<EncodeHintType, object> { { EncodeHintType.ERROR_CORRECTION, 23 } });
            RectMatrixSymbol mine = Aztec.Encode(text, new AztecOptions { ErrorControl = 23 });
            Assert.Equal(reference.Width, mine.Width);
        }
    }

    [Fact]
    public void RejectsOversizedData()
    {
        Assert.Equal(0, Aztec.Encode(new string('\u00ff', 4096), new AztecOptions()).Width);
        Assert.Equal(0, Aztec.Encode(string.Empty, new AztecOptions()).Width);
    }
}
