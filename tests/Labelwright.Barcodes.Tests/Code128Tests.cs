using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class Code128Tests
{
    private static string BitsOfValues(params int[] values)
    {
        var bits = new StringBuilder();
        foreach (int value in values)
        {
            string pattern = Code128.PatternStrings[value];
            for (int i = 0; i < pattern.Length; i++)
            {
                bits.Append(i % 2 == 0 ? '1' : '0', pattern[i] - '0');
            }
        }

        return bits.ToString();
    }

    private static int CheckValue(params int[] values)
    {
        long sum = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            sum += (long)i * values[i];
        }

        return (int)(sum % 103);
    }

    private static string BitsOf(string data, char mode)
    {
        LinearSymbol symbol = Code128.EncodeZpl(data, mode, 1);
        return LinearDecoders.RunsToBits(symbol.Runs, 1);
    }

    private static string FullBits(params int[] values)
    {
        return BitsOfValues(values) + BitsOfValues(CheckValue(values), 106);
    }

    [Fact]
    public void PatternTableIsStructurallySound()
    {
        Assert.Equal(107, Code128.PatternStrings.Length);
        var seen = new HashSet<string>();
        for (int value = 0; value < 107; value++)
        {
            string pattern = Code128.PatternStrings[value];
            int total = pattern.Sum(c => c - '0');
            Assert.Equal(value == 106 ? 13 : 11, total);
            Assert.True(seen.Add(pattern));
            if (value < 106)
            {
                Assert.Equal(6, pattern.Length);
                int barTotal = (pattern[0] - '0') + (pattern[2] - '0') + (pattern[4] - '0');
                Assert.Equal(0, barTotal % 2);
            }
        }
    }

    [Theory]
    [InlineData(0, "11011001100")]
    [InlineData(103, "11010000100")]
    [InlineData(104, "11010010000")]
    [InlineData(105, "11010011100")]
    [InlineData(33, "10100011000")]
    [InlineData(106, "1100011101011")]
    public void PublishedModulePatterns(int value, string expectedBits)
    {
        Assert.Equal(expectedBits, BitsOfValues(value));
    }

    [Fact]
    public void SubsetBDefaultMatchesHandComputedCheckCharacter()
    {
        int[] values = { 104, 48, 42, 42, 17, 18, 19, 35 };
        Assert.Equal(55, CheckValue(values));
        LinearSymbol symbol = Code128.EncodeZpl("PJJ123C", 'N', 1);
        Assert.Equal(FullBits(values), LinearDecoders.RunsToBits(symbol.Runs, 1));
        Assert.Equal(9 * 11 + 13, symbol.TotalWidth);
        Assert.Equal("PJJ123C", symbol.Text);
    }

    [Fact]
    public void AutomaticModePacksDigitPairsIntoSubsetC()
    {
        Assert.Equal(FullBits(105, 12, 34, 56), BitsOf("123456", 'A'));
        Assert.Equal(44, CheckValue(105, 12, 34, 56));
        Assert.Equal(FullBits(104, 33, 99, 12, 34), BitsOf("A1234", 'A'));
        Assert.Equal(95, CheckValue(104, 33, 99, 12, 34));
    }

    [Fact]
    public void AutomaticModeUsesSubsetAForControlCharacters()
    {
        LinearSymbol symbol = Code128.EncodeZpl("\u0001\u0002AB", 'A', 1);
        Assert.Equal(FullBits(103, 65, 66, 33, 34), LinearDecoders.RunsToBits(symbol.Runs, 1));
    }

    [Fact]
    public void InvocationCodesSelectSubsetsAndAreExcludedFromText()
    {
        LinearSymbol switched = Code128.EncodeZpl(">;12>634", 'N', 1);
        Assert.Equal(FullBits(105, 12, 100, 19, 20), LinearDecoders.RunsToBits(switched.Runs, 1));
        Assert.Equal("1234", switched.Text);

        LinearSymbol subsetA = Code128.EncodeZpl(">9AB", 'N', 1);
        Assert.Equal(FullBits(103, 33, 34), LinearDecoders.RunsToBits(subsetA.Runs, 1));
        Assert.Equal("AB", subsetA.Text);

        Assert.Equal(BitsOf(">:AB", 'N'), BitsOf("AB", 'N'));
        Assert.Equal(FullBits(105, 102, 12), BitsOf(">;>812", 'N'));
        Assert.Equal(FullBits(104, 30, 94, 62), BitsOf(">0>=><", 'N'));
    }

    [Fact]
    public void SwitchingFromSubsetBToCAndBackWorks()
    {
        LinearSymbol symbol = Code128.EncodeZpl("AB>51234>6CD", 'N', 1);
        Assert.Equal(FullBits(104, 33, 34, 99, 12, 34, 100, 35, 36), LinearDecoders.RunsToBits(symbol.Runs, 1));
    }

    [Fact]
    public void RoundTripRandomDataInManualAndAutomaticModes()
    {
        var random = new Random(1234);
        for (int iteration = 0; iteration < 600; iteration++)
        {
            int length = random.Next(1, 60);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                int kind = random.Next(4);
                if (kind == 0)
                {
                    builder.Append((char)random.Next(32, 127));
                }
                else if (kind == 1)
                {
                    builder.Append((char)random.Next('0', '9' + 1));
                }
                else if (kind == 2)
                {
                    builder.Append((char)random.Next(0, 32));
                }
                else
                {
                    builder.Append((char)random.Next('0', '9' + 1)).Append((char)random.Next('0', '9' + 1));
                }
            }

            string data = builder.ToString().Replace('>', '<');
            int moduleWidth = random.Next(1, 5);
            LinearSymbol automatic = Code128.EncodeZpl(data, 'A', moduleWidth);
            Assert.Equal(data, automatic.Text);
            Assert.Equal(data, LinearDecoders.DecodeCode128(automatic.Runs, moduleWidth));

            string printable = new string(data.Where(c => c >= 32).ToArray());
            if (printable.Length > 0)
            {
                LinearSymbol manual = Code128.EncodeZpl(printable, 'N', moduleWidth);
                Assert.Equal(printable, manual.Text);
                Assert.Equal(printable, LinearDecoders.DecodeCode128(manual.Runs, moduleWidth));
            }
        }
    }

    [Fact]
    public void AutomaticModeIsNeverLongerThanSubsetBAlone()
    {
        var random = new Random(77);
        for (int iteration = 0; iteration < 300; iteration++)
        {
            int length = random.Next(1, 40);
            var builder = new StringBuilder();
            for (int i = 0; i < length; i++)
            {
                builder.Append(random.Next(3) == 0 ? (char)random.Next(32, 127) : (char)random.Next('0', '9' + 1));
            }

            string data = builder.ToString().Replace('>', '<');
            Assert.True(Code128.EncodeZpl(data, 'A', 1).TotalWidth <= Code128.EncodeZpl(data, 'N', 1).TotalWidth);
        }
    }

    [Fact]
    public void UccCaseModePadsAndAddsMod10Check()
    {
        LinearSymbol symbol = Code128.EncodeZpl("1234567890123456789", 'U', 1);
        Assert.Equal(20, symbol.Text.Length);
        Assert.Equal(Code128.Mod10CheckDigit("1234567890123456789"), symbol.Text[19]);
        Assert.Equal(symbol.Text, LinearDecoders.DecodeCode128(symbol.Runs, 1));

        LinearSymbol padded = Code128.EncodeZpl("12", 'U', 1);
        Assert.StartsWith("120000000000000000", padded.Text);
        Assert.Equal(20, padded.Text.Length);
    }

    [Fact]
    public void UccEanModeInsertsFnc1OnlyAfterVariableLengthIdentifiers()
    {
        LinearSymbol fixedThenVariable = Code128.EncodeZpl("(01)12345678901231(10)ABC", 'D', 1);
        Assert.Equal("(01)12345678901231(10)ABC", fixedThenVariable.Text);
        Assert.Equal("0112345678901231" + "10ABC", LinearDecoders.DecodeCode128(fixedThenVariable.Runs, 1));
        int[] values = LinearDecoders.Code128Values(fixedThenVariable.Runs, 1);
        Assert.Equal(1, values.Count(v => v == 102));
        Assert.Equal(102, values[1]);

        LinearSymbol twoVariable = Code128.EncodeZpl("(10)ABC (21)XYZ", 'D', 1);
        Assert.Equal(2, LinearDecoders.Code128Values(twoVariable.Runs, 1).Count(v => v == 102));
        Assert.Equal("10ABC21XYZ", LinearDecoders.DecodeCode128(twoVariable.Runs, 1));
    }

    [Fact]
    public void ModuleWidthScalesRunsAndIsClamped()
    {
        LinearSymbol one = Code128.EncodeZpl("HELLO", 'N', 1);
        LinearSymbol three = Code128.EncodeZpl("HELLO", 'N', 3);
        Assert.Equal(one.Runs.Select(r => r * 3), three.Runs);
        Assert.Equal(one.TotalWidth * 3, three.TotalWidth);
        Assert.Equal(one.Runs.Sum(), one.TotalWidth);
        Assert.Equal(Code128.EncodeZpl("HELLO", 'N', 20).Runs, Code128.EncodeZpl("HELLO", 'N', 500).Runs);
        Assert.Equal(one.Runs, Code128.EncodeZpl("HELLO", 'N', -4).Runs);
        Assert.Equal(1, one.Runs.Length % 2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("é€")]
    public void UnencodableDataGivesEmptySymbol(string data)
    {
        LinearSymbol symbol = Code128.EncodeZpl(data, 'N', 2);
        Assert.Empty(symbol.Runs);
        Assert.Equal(0, symbol.TotalWidth);
    }

    [Fact]
    public void LoneTrailingDigitInSubsetCSwitchesToSubsetB()
    {
        LinearSymbol even = Code128.EncodeZpl(">;100200", 'N', 2);
        LinearSymbol odd = Code128.EncodeZpl(">;1002003", 'N', 2);
        Assert.Equal("1002003", odd.Text);
        Assert.Equal(even.TotalWidth + (2 * 11 * 2), odd.TotalWidth);
    }

    [Fact]
    public void InputLengthIsClamped()
    {
        LinearSymbol symbol = Code128.EncodeZpl(new string('A', 100000), 'N', 1);
        Assert.Equal(4096, symbol.Text.Length);
    }
}
