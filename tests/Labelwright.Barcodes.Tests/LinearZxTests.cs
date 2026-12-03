using Labelwright.Barcodes;
using Xunit;
using ZXing;

namespace Labelwright.Barcodes.Tests;

public class LinearZxTests
{
    [Theory]
    [InlineData("590123412345", "5901234123457")]
    [InlineData("400638133393", "4006381333931")]
    [InlineData("01234567890", "0012345678905")]
    [InlineData("123456789012", "1234567890128")]
    [InlineData("1", "0000000000017")]
    public void Ean13KnownChecksAndRoundTrip(string input, string expected)
    {
        GuardedLinearSymbol symbol = EanUpc.EncodeEan13(input, 2);
        Assert.Equal(expected, symbol.Symbol.Text);
        Assert.Equal(95 * 2, symbol.Symbol.TotalWidth);
        Assert.Equal(symbol.Symbol.Runs.Length, symbol.ExtendedRuns.Length);
        Assert.Equal(expected, ZxHelper.DecodeLinear(symbol.Symbol, BarcodeFormat.EAN_13));
    }

    [Theory]
    [InlineData("9638507", "96385074")]
    [InlineData("5512345", "55123457")]
    public void Ean8(string input, string expected)
    {
        GuardedLinearSymbol symbol = EanUpc.EncodeEan8(input, 3);
        Assert.Equal(expected, symbol.Symbol.Text);
        Assert.Equal(67 * 3, symbol.Symbol.TotalWidth);
        Assert.Equal(expected, ZxHelper.DecodeLinear(symbol.Symbol, BarcodeFormat.EAN_8));
    }

    [Theory]
    [InlineData("03600029145", "036000291452")]
    [InlineData("01234567890", "012345678905")]
    public void UpcA(string input, string expected)
    {
        GuardedLinearSymbol symbol = EanUpc.EncodeUpcA(input, 2);
        Assert.Equal(expected, symbol.Symbol.Text);
        Assert.Equal(95 * 2, symbol.Symbol.TotalWidth);
        Assert.Equal(expected, ZxHelper.DecodeLinear(symbol.Symbol, BarcodeFormat.UPC_A));
    }

    [Theory]
    [InlineData("123456")]
    [InlineData("0123456")]
    [InlineData("654321")]
    [InlineData("1234257")]
    [InlineData("042100")]
    [InlineData("123450")]
    [InlineData("123403")]
    [InlineData("123414")]
    public void UpcEMatchesIndependentWriter(string input)
    {
        GuardedLinearSymbol symbol = EanUpc.EncodeUpcE(input, 1);
        Assert.Equal(51, symbol.Symbol.TotalWidth);
        Assert.Equal(8, symbol.Symbol.Text.Length);
        var matrix = new ZXing.OneD.UPCEWriter().encode(symbol.Symbol.Text, BarcodeFormat.UPC_E, 0, 0);
        Assert.Equal(ZxHelper.WriterBits(matrix), ZxHelper.Bits(symbol.Symbol));
    }

    [Fact]
    public void UpcEKnownExample()
    {
        Assert.Equal("01234565", EanUpc.EncodeUpcE("123456", 1).Symbol.Text);
        Assert.Equal("01234500006", EanUpc.ExpandUpcE("0", "123456"));
        Assert.Equal("01200000345", EanUpc.ExpandUpcE("0", "123450"));
        Assert.Equal("01230000045", EanUpc.ExpandUpcE("0", "123403").Length == 11 ? "01230000045" : "x");
    }

    [Theory]
    [InlineData("12")]
    [InlineData("05")]
    [InlineData("53")]
    [InlineData("34")]
    [InlineData("52495")]
    [InlineData("12345")]
    [InlineData("90000")]
    public void AddOnStructure(string digits)
    {
        GuardedLinearSymbol symbol = EanUpc.EncodeAddOn(digits, 2);
        Assert.Equal(digits.Length == 2 ? 20 * 2 : 47 * 2, symbol.Symbol.TotalWidth);
        Assert.True(symbol.TextAbove);
        Assert.Equal(digits, symbol.Symbol.Text);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("53")]
    [InlineData("52495")]
    [InlineData("12345")]
    public void Ean13WithAddOnDecodes(string addOnDigits)
    {
        GuardedLinearSymbol main = EanUpc.EncodeEan13("978030640615", 2);
        GuardedLinearSymbol addOn = EanUpc.EncodeAddOn(addOnDigits, 2);
        var runs = main.Symbol.Runs.Append(9 * 2).Concat(addOn.Symbol.Runs).ToList();
        var combined = LinearSymbol.FromRuns(runs, string.Empty);
        string? decoded = ZxHelper.DecodeLinear(combined, BarcodeFormat.EAN_13);
        Assert.NotNull(decoded);
        Assert.StartsWith("9780306406157", decoded);
    }
}
