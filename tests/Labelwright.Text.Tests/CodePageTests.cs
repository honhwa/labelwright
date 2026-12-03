using System;
using System.Linq;
using Labelwright.Text.Encodings;
using Xunit;

namespace Labelwright.Text.Tests;

public class CodePageTests
{
    private static string Decode(int codeIdentifier, params int[] bytes)
    {
        return ZplCodePages.Decode(codeIdentifier, bytes.Select(value => (byte)value).ToArray());
    }

    [Theory]
    [InlineData(0, 0x80, "\u00C7")]
    [InlineData(0, 0xA5, "\u00D1")]
    [InlineData(0, 0xD5, "\u0131")]
    [InlineData(0, 0xE1, "\u00DF")]
    [InlineData(13, 0x9B, "\u00F8")]
    [InlineData(27, 0x80, "\u20AC")]
    [InlineData(27, 0xE9, "\u00E9")]
    [InlineData(27, 0x81, "\uFFFD")]
    [InlineData(31, 0xE8, "\u010D")]
    [InlineData(33, 0xC0, "\u0410")]
    [InlineData(33, 0xFF, "\u044F")]
    [InlineData(34, 0xC1, "\u0391")]
    [InlineData(35, 0xDD, "\u0130")]
    [InlineData(35, 0xFD, "\u0131")]
    [InlineData(35, 0xD0, "\u011E")]
    [InlineData(35, 0xF0, "\u011F")]
    [InlineData(35, 0xDE, "\u015E")]
    [InlineData(35, 0xFE, "\u015F")]
    [InlineData(35, 0xC7, "\u00C7")]
    [InlineData(36, 0xE0, "\u05D0")]
    public void HighHalfKnownAnswers(int codeIdentifier, int value, string expected)
    {
        Assert.Equal(expected, Decode(codeIdentifier, value));
    }

    [Theory]
    [InlineData(0, "#$@[\\]^`{|}~", "#$@[\\]^`{|}~")]
    [InlineData(1, "#$@[\\]^`{|}~", "#$@[\\]^`{|}~")]
    [InlineData(2, "#$", "\u00A3$")]
    [InlineData(3, "#@[\\]", "\u00A3\u00BE\u0133\u00BD|")]
    [InlineData(4, "[\\]{|}", "\u00C6\u00D8\u00C5\u00E6\u00F8\u00E5")]
    [InlineData(5, "$@[\\]^`{|}~", "\u00A4\u00C9\u00C4\u00D6\u00C5\u00DC\u00E9\u00E4\u00F6\u00E5\u00FC")]
    [InlineData(6, "@[\\]{|}~", "\u00A7\u00C4\u00D6\u00DC\u00E4\u00F6\u00FC\u00DF")]
    [InlineData(7, "#@[\\]`{|}~", "\u00A3\u00E0\u00B0\u00E7\u00A7\u00B5\u00E9\u00F9\u00E8\u00A8")]
    [InlineData(8, "{|}~", "\u00E9\u00F9\u00E8\u00FB")]
    [InlineData(9, "{|}~", "\u00E0\u00F2\u00E8\u00EC")]
    [InlineData(10, "@[\\]", "\u00A7\u00A1\u00D1\u00BF")]
    [InlineData(11, "#@[", "#@[")]
    [InlineData(12, "\\~", "\u00A5~")]
    [InlineData(13, "#@[\\]", "#@[\\]")]
    public void NationalVariantsRemapAsciiPositions(int codeIdentifier, string ascii, string expected)
    {
        var bytes = ascii.Select(character => (byte)character).ToArray();

        Assert.Equal(expected, ZplCodePages.Decode(codeIdentifier, bytes));
    }

    [Fact]
    public void EveryVariantKeepsLettersAndDigits()
    {
        var bytes = "AZaz09 ".Select(character => (byte)character).ToArray();
        for (var codeIdentifier = 0; codeIdentifier <= 13; codeIdentifier++)
        {
            Assert.Equal("AZaz09 ", ZplCodePages.Decode(codeIdentifier, bytes));
        }
    }

    [Fact]
    public void Utf8DecodesMultibyteSequences()
    {
        Assert.Equal("\u0130\u015F", Decode(28, 0xC4, 0xB0, 0xC5, 0x9F));
        Assert.Equal("\u20AC", Decode(28, 0xE2, 0x82, 0xAC));
        Assert.Equal("\uD83D\uDE00", Decode(28, 0xF0, 0x9F, 0x98, 0x80));
        Assert.Equal("A", Decode(28, 0x41));
    }

    [Fact]
    public void Utf8InvalidSequencesBecomeReplacement()
    {
        Assert.Equal("\uFFFD\uFFFD", Decode(28, 0xC0, 0x80));
        Assert.Equal("\uFFFD", Decode(28, 0xE2, 0x82));
        Assert.Equal("\uFFFD", Decode(28, 0xED, 0xA0, 0x80));
        Assert.Equal("\uFFFD", Decode(28, 0xF4, 0x90, 0x80, 0x80));
        Assert.Equal("\uFFFD" + "A", Decode(28, 0xE2, 0x41));
        Assert.Equal("\uFFFD", Decode(28, 0xFF));
        Assert.Equal("\uFFFD", Decode(28, 0x80));
    }

    [Fact]
    public void Utf16BigEndianHandlesSurrogates()
    {
        Assert.Equal("A\uD83D\uDE00", Decode(29, 0x00, 0x41, 0xD8, 0x3D, 0xDE, 0x00));
        Assert.Equal("\uFFFDA", Decode(29, 0xD8, 0x00, 0x00, 0x41));
        Assert.Equal("\uFFFD", Decode(29, 0xDE, 0x00));
        Assert.Equal("A\uFFFD", Decode(29, 0x00, 0x41, 0x00));
    }

    [Fact]
    public void Utf16LittleEndianHandlesSurrogates()
    {
        Assert.Equal("A\uD83D\uDE00", Decode(30, 0x41, 0x00, 0x3D, 0xD8, 0x00, 0xDE));
        Assert.Equal("\u0130", Decode(30, 0x30, 0x01));
        Assert.Equal("\uFFFD", Decode(30, 0x3D, 0xD8));
    }

    [Fact]
    public void LegacyUcs2DecodesBigEndian()
    {
        Assert.Equal("\u00C7", Decode(17, 0x00, 0xC7));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(13, true)]
    [InlineData(17, true)]
    [InlineData(27, true)]
    [InlineData(28, true)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(33, true)]
    [InlineData(36, true)]
    [InlineData(14, false)]
    [InlineData(15, false)]
    [InlineData(16, false)]
    [InlineData(18, false)]
    [InlineData(23, false)]
    [InlineData(24, false)]
    [InlineData(25, false)]
    [InlineData(26, false)]
    [InlineData(32, false)]
    [InlineData(37, false)]
    [InlineData(-1, false)]
    public void SupportMatrix(int codeIdentifier, bool supported)
    {
        Assert.Equal(supported, ZplCodePages.IsSupported(codeIdentifier));
        Assert.Equal(supported, ZplCodePages.TryDecode(codeIdentifier, new byte[] { 0x41 }, out _));
    }

    [Fact]
    public void UnsupportedAsianSetsAreFlagged()
    {
        Assert.True(ZplCodePages.IsDoubleByteAsian(15));
        Assert.True(ZplCodePages.IsDoubleByteAsian(26));
        Assert.False(ZplCodePages.IsDoubleByteAsian(17));
        Assert.False(ZplCodePages.IsDoubleByteAsian(13));
    }

    [Fact]
    public void UnsupportedDecodeKeepsAsciiAndMarksHighBytes()
    {
        ZplCodePages.TryDecode(15, new byte[] { 0x41, 0x82, 0xA0 }, out var text);

        Assert.Equal("A\uFFFD\uFFFD", text);
    }

    [Fact]
    public void RemapPairsReplaceBytesBeforeDecoding()
    {
        var remap = ByteRemap.FromPairs(new[] { 0x41, 0x42, 0x23, 0xD5 });

        var text = ZplCodePages.Decode(13, new byte[] { 0x41, 0x23, 0x43 }, remap);

        Assert.Equal("B\u0131C", text);
    }

    [Fact]
    public void RemapIgnoresInvalidPairsAndOddTail()
    {
        var remap = ByteRemap.FromPairs(new[] { 300, 1, 65, -4, 66, 67, 99 });

        Assert.Equal("ACA", ZplCodePages.Decode(13, new byte[] { 0x41, 0x42, 0x41 }, remap));
    }

    [Fact]
    public void RemapCapsPairCount()
    {
        var pairs = new int[2000];
        for (var i = 0; i < pairs.Length; i += 2)
        {
            pairs[i] = i / 2 % 256;
            pairs[i + 1] = 0x58;
        }

        var remap = ByteRemap.FromPairs(pairs);

        Assert.Equal("X", ZplCodePages.Decode(13, new byte[] { 0x41 }, remap));
        Assert.True(ZplCodePages.SupportsRemap(1));
        Assert.False(ZplCodePages.SupportsRemap(28));
    }

    [Fact]
    public void RemapIsIgnoredForUnicodeEncodings()
    {
        var remap = ByteRemap.FromPairs(new[] { 0x41, 0x42 });

        Assert.Equal("A", ZplCodePages.Decode(28, new byte[] { 0x41 }, remap));
    }

    [Fact]
    public void FuzzedBytesNeverThrowAndUnicodeOutputIsWellFormed()
    {
        var random = new Random(20260203);
        for (var iteration = 0; iteration < 3000; iteration++)
        {
            var data = new byte[random.Next(0, 300)];
            random.NextBytes(data);
            var remap = ByteRemap.FromPairs(Enumerable.Range(0, random.Next(0, 40)).Select(_ => random.Next(-5, 300)).ToArray());
            for (var codeIdentifier = -2; codeIdentifier <= 40; codeIdentifier++)
            {
                var text = ZplCodePages.Decode(codeIdentifier, data, remap);
                ZplCodePages.TryDecode(codeIdentifier, data, out var again);
                Assert.True(text.Length <= data.Length + 1);
                if (codeIdentifier == 28 || codeIdentifier == 29 || codeIdentifier == 30 || codeIdentifier == 17)
                {
                    AssertWellFormed(text);
                }
            }
        }
    }

    private static void AssertWellFormed(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]))
            {
                Assert.True(i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]));
                i++;
            }
            else
            {
                Assert.False(char.IsLowSurrogate(text[i]));
            }
        }
    }
}
