using Labelwright.Barcodes;
using Xunit;
using ZXing;
using ZXing.OneD;

namespace Labelwright.Barcodes.Tests;

public class LinearMoreTests
{
    [Theory]
    [InlineData("TEST93")]
    [InlineData("CODE 93")]
    [InlineData("0123456789")]
    [InlineData("A-B.C $/+%")]
    public void Code93MatchesIndependentWriter(string data)
    {
        LinearSymbol symbol = Code93.Encode(data, 1, false);
        var matrix = new Code93Writer().encode(data, BarcodeFormat.CODE_93, 0, 0);
        Assert.Equal(ZxHelper.WriterBits(matrix), ZxHelper.Bits(symbol).TrimEnd('0'));
        Assert.Equal(data, symbol.Text);
    }

    [Theory]
    [InlineData("TEST93")]
    [InlineData("Hello World! #1")]
    [InlineData("a=b;c")]
    public void Code93RoundTripsThroughDecoder(string data)
    {
        LinearSymbol symbol = Code93.Encode(data, 2, false);
        Assert.Equal(data, ZxHelper.DecodeLinear(symbol, BarcodeFormat.CODE_93));
    }

    [Fact]
    public void Code93PrintsCheckCharactersWhenAsked()
    {
        Assert.Equal("TEST93+6", Code93.Encode("TEST93", 1, true).Text);
    }

    [Theory]
    [InlineData("A12345B", 'A', 'B')]
    [InlineData("A1234$567C", 'A', 'C')]
    [InlineData("31117013206375", 'A', 'B')]
    public void CodabarRoundTripAndWriter(string full, char start, char stop)
    {
        string body = full.Substring(1, full.Length - 2);
        if (full.Length > 2 && !char.IsLetter(full[^1]))
        {
            body = full;
            start = 'A';
            stop = 'B';
        }

        LinearSymbol symbol = Codabar.Encode(body, false, start, stop, 1, 2.0);
        string decoded = start + body + stop;
        Assert.Equal(decoded, symbol.Text);
        Assert.Equal(ZxHelper.WriterBits(new CodaBarWriter().encode(decoded, BarcodeFormat.CODABAR, 0, 0)), ZxHelper.Bits(symbol));
        string? read = ZxHelper.DecodeLinear(Codabar.Encode(body, false, start, stop, 2, 2.0), BarcodeFormat.CODABAR);
        Assert.NotNull(read);
        Assert.Contains(body, read);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("0000")]
    [InlineData("987654321")]
    public void MsiMatchesIndependentWriterAndDecoder(string data)
    {
        Assert.Equal(ZxHelper.WriterBits(new MSIWriter().encode(data, BarcodeFormat.MSI, 0, 0)), ZxHelper.Bits(Msi.Encode(data, 'A', false, 1, 2.0)));
        string withMod10 = data + Msi.Mod10(data);
        Assert.Equal(ZxHelper.WriterBits(new MSIWriter().encode(withMod10, BarcodeFormat.MSI, 0, 0)), ZxHelper.Bits(Msi.Encode(data, 'B', true, 1, 2.0)));
        Assert.Equal(data, ZxHelper.DecodeLinear(Msi.Encode(data, 'A', false, 2, 2.0), BarcodeFormat.MSI));
    }

    [Fact]
    public void MsiCheckDigitsKnownValues()
    {
        Assert.Equal("4", Msi.Mod10("1234567"));
        Assert.Equal("5", Msi.Mod10("12345"));
        Assert.Equal("4", Msi.Mod11("1234567"));
        Assert.Equal("10", Msi.Mod11("6"));
    }

    [Fact]
    public void Code11KnownCheckDigits()
    {
        Assert.Equal("123-455", Code11.Encode("123-45", 1, 1, 3.0).Text);
        Assert.Equal("123-4552", Code11.Encode("123-45", 2, 1, 3.0).Text);
    }

    [Fact]
    public void PostnetDigitsAndCheck()
    {
        HeightBarSymbol symbol = Postnet.Encode("55555", false, 4);
        Assert.Equal("555555", symbol.Text);
        Assert.Equal(2 + 6 * 5, symbol.TallBars.Length);
        Assert.True(symbol.TallBars[0] && symbol.TallBars[^1]);
        Assert.Equal(symbol.TotalWidth, (symbol.TallBars.Length - 1) * symbol.Pitch + symbol.BarWidth);
        HeightBarSymbol planet = Postnet.Encode("55555", true, 4);
        for (int i = 1; i < symbol.TallBars.Length - 1; i++)
        {
            Assert.NotEqual(symbol.TallBars[i], planet.TallBars[i]);
        }

        HeightBarSymbol nineDigit = Postnet.Encode("123456789", false, 4);
        Assert.Equal("1234567895", nineDigit.Text);
    }

    [Fact]
    public void PostnetKnownPattern()
    {
        HeightBarSymbol symbol = Postnet.Encode("0", false, 4);
        string bits = string.Concat(symbol.TallBars.Select(tall => tall ? '1' : '0'));
        Assert.Equal("1" + "11000" + "11000" + "1", bits);
    }

    [Fact]
    public void TwoOfFiveStructure()
    {
        LinearSymbol symbol = TwoOfFive.Encode("12", false, 1, 3.0);
        Assert.Equal("12", symbol.Text);
        Assert.Equal(1, symbol.Runs.Length % 2);
        Assert.Equal(9 + 10 + 10 + 1 + 9, symbol.Runs.Length);
    }

    [Fact]
    public void PlesseyStructureAndCheck()
    {
        LinearSymbol symbol = Plessey.Encode("12345", true, 1, 3.0);
        Assert.Equal(1, symbol.Runs.Length % 2);
        Assert.Equal(7, symbol.Text.Length);
        Assert.Equal((4 + 20 + 8) * 2 + 9, symbol.Runs.Length);
    }

    [Fact]
    public void EmptyInputsGiveEmptySymbols()
    {
        Assert.Empty(Code93.Encode("", 1, false).Runs);
        Assert.Empty(Codabar.Encode("zzz", false, 'A', 'B', 1, 3).Runs);
        Assert.Empty(Code11.Encode("abc", 1, 1, 3).Runs);
        Assert.Empty(Msi.Encode("abc", 'A', false, 1, 3).Runs);
        Assert.Empty(Plessey.Encode("xyz", false, 1, 3).Runs);
        Assert.Empty(TwoOfFive.Encode("abc", false, 1, 3).Runs);
        Assert.Empty(Postnet.Encode("abc", false, 1).TallBars);
        Assert.Empty(EanUpc.EncodeEan13("abc", 1).Symbol.Runs);
        Assert.Empty(EanUpc.EncodeAddOn("", 1).Symbol.Runs);
    }
}

public class Code128UccEanTests
{
    [Fact]
    public void CheckDigitsAreAppendedAndKnownGtinMatches()
    {
        LinearSymbol gtin = Code128.EncodeZpl("(01)0950110153000", 'D', 1);
        Assert.Equal("(01)09501101530003", gtin.Text);
        LinearSymbol sscc = Code128.EncodeZpl("(00)00614141123456789", 'D', 1);
        Assert.Equal("(00)00614141123456789" + Code128.Mod10CheckDigit("00614141123456789"), sscc.Text);
        LinearSymbol already = Code128.EncodeZpl("(01)09501101530003", 'D', 1);
        Assert.Equal(gtin.Runs, already.Runs);
    }

    [Fact]
    public void FixedLengthIdentifiersDoNotGetFnc1AndVariableOnesDo()
    {
        int[] values = Labelwright.Barcodes.Tests.LinearDecoders.Code128Values(Code128.EncodeZpl("(01)09501101530003(17)261231(10)ABC123(21)987", 'D', 1).Runs, 1);
        Assert.Equal(2, values.Count(value => value == 102));
        Assert.Equal(102, values[1]);
    }
}
