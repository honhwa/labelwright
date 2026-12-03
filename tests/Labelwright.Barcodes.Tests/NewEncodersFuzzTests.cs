using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class NewEncodersFuzzTests
{
    private static string RandomString(Random random, int maxLength)
    {
        int length = random.Next(0, maxLength + 1);
        var builder = new StringBuilder(length);
        int profile = random.Next(6);
        for (int i = 0; i < length; i++)
        {
            builder.Append(profile switch
            {
                0 => (char)random.Next(0, 65536),
                1 => (char)random.Next(0, 256),
                2 => (char)random.Next(0xD800, 0xE000),
                3 => (char)('0' + random.Next(10)),
                4 => "()<>_~^ABab019 \u001d\u001e"[random.Next(17)],
                _ => (char)random.Next(32, 127),
            });
        }

        return builder.ToString();
    }

    [Fact]
    public void LinearEncodersNeverThrow()
    {
        var random = new Random(777);
        double[] ratios = { double.NaN, double.PositiveInfinity, -3, 0, 2, 2.5, 3, 50 };
        for (int iteration = 0; iteration < 4000; iteration++)
        {
            string data = RandomString(random, iteration % 61 == 0 ? 5000 : 80);
            int moduleWidth = random.Next(-5, 60);
            double ratio = ratios[random.Next(ratios.Length)];
            Assert.NotNull(EanUpc.EncodeEan13(data, moduleWidth).Symbol);
            Assert.NotNull(EanUpc.EncodeEan8(data, moduleWidth).Symbol);
            Assert.NotNull(EanUpc.EncodeUpcA(data, moduleWidth).Symbol);
            Assert.NotNull(EanUpc.EncodeUpcE(data, moduleWidth).Symbol);
            Assert.NotNull(EanUpc.EncodeAddOn(data, moduleWidth).Symbol);
            AssertLinear(Code93.Encode(data, moduleWidth, random.Next(2) == 0));
            AssertLinear(Codabar.Encode(data, random.Next(2) == 0, (char)random.Next(0, 128), (char)random.Next(0, 128), moduleWidth, ratio));
            AssertLinear(Code11.Encode(data, random.Next(-1, 4), moduleWidth, ratio));
            AssertLinear(Msi.Encode(data, (char)random.Next(0, 128), random.Next(2) == 0, moduleWidth, ratio));
            AssertLinear(Plessey.Encode(data, random.Next(2) == 0, moduleWidth, ratio));
            AssertLinear(TwoOfFive.Encode(data, random.Next(2) == 0, moduleWidth, ratio));
            Assert.NotNull(Postnet.Encode(data, random.Next(2) == 0, moduleWidth));
            AssertLinear(Code128.EncodeZpl(data, "UDNA"[random.Next(4)], moduleWidth));
        }
    }

    private static void AssertLinear(LinearSymbol symbol)
    {
        Assert.NotNull(symbol);
        if (symbol.Runs.Length == 0)
        {
            Assert.Equal(0, symbol.TotalWidth);
            return;
        }

        Assert.Equal(1, symbol.Runs.Length % 2);
        Assert.Equal(symbol.Runs.Sum(), symbol.TotalWidth);
        Assert.All(symbol.Runs, run => Assert.True(run > 0));
    }

    [Fact]
    public void MatrixEncodersNeverThrow()
    {
        var random = new Random(888);
        for (int iteration = 0; iteration < 1500; iteration++)
        {
            string data = RandomString(random, iteration % 40 == 0 ? 6000 : iteration % 7 == 0 ? 800 : 60);
            var dm = DataMatrix.Encode(data, new DataMatrixOptions { Columns = random.Next(-5, 150), Rows = random.Next(-5, 150), Escape = (char)random.Next(0, 128), Rectangular = random.Next(2) == 0 });
            Assert.True(dm.Width == 0 || dm.Width >= 8);
            var pdf = Pdf417.Encode(data, new Pdf417Options { Columns = random.Next(-5, 40), Rows = random.Next(-5, 100), SecurityLevel = random.Next(-2, 12), Truncated = random.Next(2) == 0, RowHeightModules = random.Next(-3, 30) });
            Assert.True(pdf.Width == 0 || pdf.Height >= 3);
            var az = Aztec.Encode(data, new AztecOptions { ErrorControl = random.Next(-5, 400) });
            Assert.True(az.Width == 0 || az.Width >= 11);
            var maxi = MaxiCode.Encode(data, random.Next(-1, 9));
            Assert.True(maxi.Rows == 0 || maxi.Rows == 33);
            Assert.True(maxi.Get(-1, -1) == false);
        }
    }

    [Fact]
    public void QrKanjiDoesNotThrow()
    {
        var random = new Random(999);
        for (int iteration = 0; iteration < 500; iteration++)
        {
            string data = "MM,K" + RandomString(random, 60);
            Assert.NotNull(QrCode.EncodeZpl(data, 2));
        }
    }
}
