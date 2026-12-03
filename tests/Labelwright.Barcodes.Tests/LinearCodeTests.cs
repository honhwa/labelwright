using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class Code39Tests
{
    [Fact]
    public void PatternTableHasThreeWideElementsInValidPositions()
    {
        Assert.Equal(43, Code39.Patterns.Length);
        Assert.Equal(43, Code39.Alphabet.Length);
        Assert.Equal(43, Code39.Patterns.Distinct().Count());
        for (int index = 0; index < 43; index++)
        {
            string pattern = Code39.Patterns[index];
            Assert.Equal(9, pattern.Length);
            Assert.Equal(3, pattern.Count(c => c == 'w'));
            int wideBars = 0;
            int wideSpaces = 0;
            for (int i = 0; i < 9; i++)
            {
                if (pattern[i] == 'w')
                {
                    if (i % 2 == 0)
                    {
                        wideBars++;
                    }
                    else
                    {
                        wideSpaces++;
                    }
                }
            }

            bool symbolsWithWideSpaces = "$/+%".Contains(Code39.Alphabet[index]);
            Assert.True(symbolsWithWideSpaces ? wideSpaces == 3 : wideBars == 2 && wideSpaces == 1, Code39.Alphabet[index].ToString());
        }

        Assert.Equal(3, Code39.StartStopPattern.Count(c => c == 'w'));
    }

    [Fact]
    public void KnownMod43CheckCharacter()
    {
        Assert.Equal("CODE39W", Code39.Encode("CODE39", true, 1, 3.0).Text);
        Assert.Equal("CODE39", Code39.Encode("CODE39", false, 1, 3.0).Text);
    }

    [Theory]
    [InlineData(1, 3.0, 3)]
    [InlineData(1, 2.0, 2)]
    [InlineData(1, 2.4, 2)]
    [InlineData(1, 2.5, 3)]
    [InlineData(2, 2.3, 5)]
    [InlineData(2, 3.0, 6)]
    [InlineData(3, 2.0, 6)]
    [InlineData(2, 9.0, 6)]
    [InlineData(2, 0.1, 4)]
    public void WideBarWidthFollowsRatio(int moduleWidth, double ratio, int expectedWide)
    {
        LinearSymbol symbol = Code39.Encode("A", false, moduleWidth, ratio);
        Assert.Equal(expectedWide, symbol.Runs.Max());
        Assert.Equal(moduleWidth, symbol.Runs.Min());
    }

    [Fact]
    public void TotalWidthMatchesStructure()
    {
        LinearSymbol symbol = Code39.Encode("A", false, 1, 3.0);
        Assert.Equal(47, symbol.TotalWidth);
        Assert.Equal(29, symbol.Runs.Length);
    }

    [Fact]
    public void RoundTripAllCharactersWithAndWithoutCheck()
    {
        var random = new Random(5);
        for (int iteration = 0; iteration < 300; iteration++)
        {
            int length = random.Next(1, 40);
            string data = new string(Enumerable.Range(0, length).Select(_ => Code39.Alphabet[random.Next(43)]).ToArray());
            int moduleWidth = random.Next(1, 6);
            double ratio = 2.0 + random.Next(0, 11) / 10.0;
            bool check = random.Next(2) == 0;
            LinearSymbol symbol = Code39.Encode(data, check, moduleWidth, ratio);
            int wide = BarcodeLimits.WideWidth(moduleWidth, ratio);
            string? decoded = LinearDecoders.DecodeCode39(symbol.Runs, moduleWidth, wide);
            Assert.Equal(symbol.Text, decoded);
            Assert.Equal(check ? length + 1 : length, symbol.Text.Length);
            Assert.StartsWith(data, symbol.Text);
        }
    }

    [Theory]
    [InlineData("abc", "ABC")]
    [InlineData("A#B", "AB")]
    [InlineData("A*B", "AB")]
    [InlineData("12-.", "12-.")]
    public void NormalizesAndDropsInvalidCharacters(string input, string expected)
    {
        Assert.Equal(expected, Code39.Encode(input, false, 1, 3.0).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("***")]
    [InlineData("é#")]
    public void UnencodableGivesEmptySymbol(string input)
    {
        LinearSymbol symbol = Code39.Encode(input, true, 2, 3.0);
        Assert.Empty(symbol.Runs);
        Assert.Equal(0, symbol.TotalWidth);
    }
}

public class Interleaved2of5Tests
{
    [Fact]
    public void DigitPatternTable()
    {
        Assert.Equal(10, Interleaved2of5.DigitPatterns.Length);
        Assert.Equal(10, Interleaved2of5.DigitPatterns.Distinct().Count());
        Assert.All(Interleaved2of5.DigitPatterns, pattern => Assert.Equal(2, pattern.Count(c => c == 'w')));
    }

    [Fact]
    public void KnownStructureAndWidth()
    {
        LinearSymbol symbol = Interleaved2of5.Encode("12", false, 1, 3.0);
        Assert.Equal(27, symbol.TotalWidth);
        Assert.Equal(17, symbol.Runs.Length);
        Assert.Equal("12", symbol.Text);
        Assert.Equal("12", LinearDecoders.DecodeInterleaved(symbol.Runs, 1, 3));
    }

    [Fact]
    public void OddLengthGetsLeadingZero()
    {
        Assert.Equal("0123", Interleaved2of5.Encode("123", false, 1, 3.0).Text);
    }

    [Fact]
    public void Mod10CheckDigit()
    {
        Assert.Equal("12345670", Interleaved2of5.Encode("1234567", true, 1, 3.0).Text);
        Assert.Equal("1236", Interleaved2of5.Encode("123", true, 1, 3.0).Text);
        Assert.Equal("0123", Interleaved2of5.Encode("12", true, 1, 3.0).Text);
    }

    [Fact]
    public void NonDigitsAreStripped()
    {
        Assert.Equal("1234", Interleaved2of5.Encode("1a2-3 4", false, 1, 3.0).Text);
    }

    [Fact]
    public void RoundTripRandomDigits()
    {
        var random = new Random(9);
        for (int iteration = 0; iteration < 300; iteration++)
        {
            int length = random.Next(1, 50);
            string data = new string(Enumerable.Range(0, length).Select(_ => (char)('0' + random.Next(10))).ToArray());
            int moduleWidth = random.Next(1, 6);
            double ratio = 2.0 + random.Next(0, 11) / 10.0;
            bool check = random.Next(2) == 0;
            LinearSymbol symbol = Interleaved2of5.Encode(data, check, moduleWidth, ratio);
            int wide = BarcodeLimits.WideWidth(moduleWidth, ratio);
            Assert.Equal(symbol.Text, LinearDecoders.DecodeInterleaved(symbol.Runs, moduleWidth, wide));
            Assert.Equal(0, symbol.Text.Length % 2);
            Assert.EndsWith(data, check ? symbol.Text.Substring(0, symbol.Text.Length - 1) : symbol.Text);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    public void UnencodableGivesEmptySymbol(string input)
    {
        LinearSymbol symbol = Interleaved2of5.Encode(input, false, 2, 3.0);
        Assert.Empty(symbol.Runs);
    }
}
