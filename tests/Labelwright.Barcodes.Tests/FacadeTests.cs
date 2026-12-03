using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class FacadeTests
{
    private static readonly string[] Commands =
    {
        "BC", "B3", "B2", "BQ", "BE", "B8", "BU", "B9", "BS", "BA", "BK", "B1", "BM", "BP", "BJ", "BI", "BL", "BZ", "BX", "B7", "B0", "BO", "BD", "BF", "BR", "XX", string.Empty,
    };

    private static string RandomString(Random random, int maxLength)
    {
        int length = random.Next(0, maxLength + 1);
        var builder = new StringBuilder(length);
        int profile = random.Next(5);
        for (int i = 0; i < length; i++)
        {
            builder.Append(profile switch
            {
                0 => (char)random.Next(0, 65536),
                1 => (char)random.Next(0, 32),
                2 => (char)random.Next(0xD800, 0xE000),
                3 => (char)('0' + random.Next(10)),
                _ => (char)random.Next(32, 127),
            });
        }

        return builder.ToString();
    }

    [Fact]
    public void FuzzEveryCommandWithRandomParametersAndData()
    {
        var random = new Random(424242);
        string[] sampleParameters = { string.Empty, "N", "Y", "A", "B", "0", "1", "2", "5", "23", "101", "232", "200", "-5", "99999999999", "x", "_", "UCD", "\u0001" };
        for (int iteration = 0; iteration < 6000; iteration++)
        {
            string command = Commands[random.Next(Commands.Length)];
            int parameterCount = random.Next(0, 10);
            var parameters = new List<string?>();
            for (int i = 0; i < parameterCount; i++)
            {
                parameters.Add(random.Next(12) == 0 ? null : sampleParameters[random.Next(sampleParameters.Length)]);
            }

            string data = RandomString(random, iteration % 97 == 0 ? 6000 : 60);
            BarcodeResult result = BarcodeFacade.Encode(command, parameters, data, random.Next(-3, 40), random.Next(4) == 0 ? double.NaN : random.NextDouble() * 5);
            Assert.NotNull(result);
            if (!BarcodeFacade.IsSupported(command))
            {
                Assert.Equal(BarcodeResultKind.NotSupported, result.Kind);
            }

            AssertConsistent(result);
        }
    }

    private static void AssertConsistent(BarcodeResult result)
    {
        switch (result.Kind)
        {
            case BarcodeResultKind.Linear:
                Assert.NotNull(result.Linear);
                Assert.True(result.Linear!.Runs.Length % 2 == 1);
                Assert.Equal(result.Linear.Runs.Sum(), result.Linear.TotalWidth);
                Assert.All(result.Linear.Runs, run => Assert.True(run > 0));
                break;
            case BarcodeResultKind.GuardedLinear:
                Assert.Equal(result.GuardedLinear!.Symbol.Runs.Length, result.GuardedLinear.ExtendedRuns.Length);
                break;
            case BarcodeResultKind.HeightBars:
                Assert.True(result.HeightBars!.TallBars.Length > 0);
                break;
            case BarcodeResultKind.Matrix:
                Assert.True(result.Matrix!.Size >= 21);
                break;
            case BarcodeResultKind.RectMatrix:
                Assert.True(result.RectMatrix!.Width > 0 && result.RectMatrix.Height > 0);
                break;
            case BarcodeResultKind.HexGrid:
                Assert.Equal(33, result.HexGrid!.Rows);
                break;
        }
    }

    [Fact]
    public void RoutesEachCommandToTheRightEncoder()
    {
        Assert.Equal(BarcodeResultKind.Linear, BarcodeFacade.Encode("^BC", new string?[] { "N", "100", "Y", "N", "N", "N" }, "ABC123", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.Linear, BarcodeFacade.Encode("B3", new string?[] { "N", "Y" }, "CODE39", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.Linear, BarcodeFacade.Encode("B2", Array.Empty<string?>(), "1234", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.Matrix, BarcodeFacade.Encode("BQ", new string?[] { "N", "2", "5" }, "QA,hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.GuardedLinear, BarcodeFacade.Encode("BE", Array.Empty<string?>(), "590123412345", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.GuardedLinear, BarcodeFacade.Encode("BS", Array.Empty<string?>(), "12", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.HeightBars, BarcodeFacade.Encode("BZ", Array.Empty<string?>(), "12345", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.RectMatrix, BarcodeFacade.Encode("BX", new string?[] { "N", "10", "200" }, "Hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.RectMatrix, BarcodeFacade.Encode("B7", Array.Empty<string?>(), "Hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.RectMatrix, BarcodeFacade.Encode("B0", Array.Empty<string?>(), "Hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.HexGrid, BarcodeFacade.Encode("BD", new string?[] { "4" }, "Hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.NotSupported, BarcodeFacade.Encode("BF", Array.Empty<string?>(), "Hello", 2, 3).Kind);
        Assert.Equal(BarcodeResultKind.Empty, BarcodeFacade.Encode("BC", Array.Empty<string?>(), "\u00e9", 2, 3).Kind);
    }

    [Fact]
    public void ParametersChangeTheOutput()
    {
        BarcodeResult rectangular = BarcodeFacade.Encode("BX", new string?[] { "N", "10", "200", "0", "0", "6", "_", "2" }, "Hi", 2, 3);
        Assert.NotEqual(rectangular.RectMatrix!.Width, rectangular.RectMatrix.Height);
        BarcodeResult columns = BarcodeFacade.Encode("B7", new string?[] { "N", "9", "2", "5" }, "Hello", 2, 3);
        Assert.Equal(17 * 5 + 69, columns.RectMatrix!.Width);
        Assert.Equal(5, columns.RectMatrix.RowHeightModules);
        BarcodeResult automatic = BarcodeFacade.Encode("BC", new string?[] { "N", "50", "N", "N", "N", "A" }, "123456", 1, 3);
        BarcodeResult manual = BarcodeFacade.Encode("BC", new string?[] { "N", "50", "N", "N", "N", "N" }, "123456", 1, 3);
        Assert.True(automatic.Linear!.TotalWidth < manual.Linear!.TotalWidth);
        BarcodeResult planet = BarcodeFacade.Encode("BZ", new string?[] { "N", "30", "Y", "N", "1" }, "55555", 2, 3);
        BarcodeResult postnet = BarcodeFacade.Encode("BZ", new string?[] { "N", "30", "Y", "N", "0" }, "55555", 2, 3);
        Assert.NotEqual(planet.HeightBars!.TallBars[2], postnet.HeightBars!.TallBars[2]);
        Assert.Equal(BarcodeResultKind.NotSupported, BarcodeFacade.Encode("BZ", new string?[] { "N", "30", "Y", "N", "3" }, "55555", 2, 3).Kind);
    }

    [Fact]
    public void NullAndGarbageInputsNeverThrow()
    {
        Assert.Equal(BarcodeResultKind.NotSupported, BarcodeFacade.Encode(null!, null, null, 0, 0).Kind);
        Assert.Equal(BarcodeResultKind.Empty, BarcodeFacade.Encode("BC", null, null, 0, 0).Kind);
        Assert.False(BarcodeFacade.IsSupported(null!));
    }
}
