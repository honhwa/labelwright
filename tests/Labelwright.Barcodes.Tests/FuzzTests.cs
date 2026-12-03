using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class FuzzTests
{
    private static string RandomString(Random random, int maxLength)
    {
        int length = random.Next(0, maxLength + 1);
        var builder = new StringBuilder(length);
        int profile = random.Next(6);
        for (int i = 0; i < length; i++)
        {
            switch (profile)
            {
                case 0:
                    builder.Append((char)random.Next(0, 65536));
                    break;
                case 1:
                    builder.Append((char)random.Next(0, 32));
                    break;
                case 2:
                    builder.Append((char)random.Next(0xD800, 0xE000));
                    break;
                case 3:
                    builder.Append(">0123456789:;<=ABab,"[random.Next(20)]);
                    break;
                case 4:
                    builder.Append((char)random.Next('0', '9' + 1));
                    break;
                default:
                    builder.Append((char)random.Next(32, 127));
                    break;
            }
        }

        return builder.ToString();
    }

    private static void AssertLinearInvariants(LinearSymbol symbol)
    {
        Assert.NotNull(symbol);
        Assert.NotNull(symbol.Runs);
        Assert.NotNull(symbol.Text);
        if (symbol.Runs.Length == 0)
        {
            Assert.Equal(0, symbol.TotalWidth);
            return;
        }

        Assert.Equal(1, symbol.Runs.Length % 2);
        Assert.All(symbol.Runs, run => Assert.True(run > 0 && run <= 20 * 4));
        Assert.Equal(symbol.Runs.Sum(), symbol.TotalWidth);
    }

    [Fact]
    public void LinearEncodersNeverThrowOnRandomInput()
    {
        var random = new Random(987654321);
        double[] ratios = { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1, 0, 2, 2.5, 3, 99, double.MaxValue };
        for (int iteration = 0; iteration < 4000; iteration++)
        {
            string data = RandomString(random, iteration % 50 == 0 ? 6000 : 120);
            int moduleWidth = random.Next(-5, 60);
            double ratio = ratios[random.Next(ratios.Length)];
            char mode = "NUADxn\0Z"[random.Next(8)];
            AssertLinearInvariants(Code128.EncodeZpl(data, mode, moduleWidth));
            AssertLinearInvariants(Code39.Encode(data, random.Next(2) == 0, moduleWidth, ratio));
            AssertLinearInvariants(Interleaved2of5.Encode(data, random.Next(2) == 0, moduleWidth, ratio));
        }
    }

    [Fact]
    public void LinearEncodersAcceptNullLikeInputs()
    {
        AssertLinearInvariants(Code128.EncodeZpl(string.Empty, 'N', 1));
        AssertLinearInvariants(Code39.Encode(string.Empty, true, 1, 3));
        AssertLinearInvariants(Interleaved2of5.Encode(string.Empty, true, 1, 3));
        Assert.Empty(Code128.EncodeZpl(null!, 'N', 1).Runs);
        Assert.Empty(Code39.Encode(null!, false, 1, 3).Runs);
        Assert.Equal(0, QrCode.EncodeZpl(null!, 2).Size);
    }

    [Fact]
    public void QrEncoderNeverThrowsOnRandomInput()
    {
        var random = new Random(555);
        string[] prefixes = { string.Empty, "QA,", "HM,B0003", "LM,N", "MM,A", "ZZ,", "QM,K", "HA,", "MM,B9999" };
        for (int iteration = 0; iteration < 1500; iteration++)
        {
            int maxLength = iteration % 100 == 0 ? 6000 : iteration % 7 == 0 ? 1500 : 80;
            string data = prefixes[random.Next(prefixes.Length)] + RandomString(random, maxLength);
            MatrixSymbol symbol = QrCode.EncodeZpl(data, random.Next(-1, 4));
            Assert.NotNull(symbol);
            if (symbol.Size == 0)
            {
                Assert.False(symbol.Get(0, 0));
                continue;
            }

            Assert.Equal(1, symbol.Size % 2);
            Assert.True(symbol.Size >= 21 && symbol.Size <= 177 && (symbol.Size - 17) % 4 == 0);
            Assert.False(symbol.Get(-1, 0));
            Assert.False(symbol.Get(0, symbol.Size));
        }
    }

    [Fact]
    public void EncodersAreThreadSafe()
    {
        var failures = new List<string>();
        Parallel.For(0, 8, worker =>
        {
            var random = new Random(worker);
            for (int i = 0; i < 100; i++)
            {
                string data = RandomString(random, 200);
                string first = string.Join(",", Code128.EncodeZpl(data, 'A', 2).Runs);
                string second = string.Join(",", Code128.EncodeZpl(data, 'A', 2).Runs);
                if (first != second)
                {
                    lock (failures)
                    {
                        failures.Add(data);
                    }
                }

                QrCode.EncodeZpl("QA," + data, 2);
            }
        });
        Assert.Empty(failures);
    }
}
