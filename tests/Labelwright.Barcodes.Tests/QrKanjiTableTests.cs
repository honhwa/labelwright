using System.Text;
using Labelwright.Barcodes;
using Xunit;

namespace Labelwright.Barcodes.Tests;

public class QrKanjiTableTests
{
    private static int[]? Reference(Encoding encoding, char character)
    {
        byte[] encoded;
        try
        {
            encoded = encoding.GetBytes(new[] { character });
        }
        catch (EncoderFallbackException)
        {
            return null;
        }

        if (encoded.Length != 2)
        {
            return null;
        }

        int value = (encoded[0] << 8) | encoded[1];
        if (value >= 0x8140 && value <= 0x9FFC)
        {
            value -= 0x8140;
        }
        else if (value >= 0xE040 && value <= 0xEBBF)
        {
            value -= 0xC140;
        }
        else
        {
            return null;
        }

        return new[] { (value >> 8) * 0xC0 + (value & 0xFF) };
    }

    [Fact]
    public void EveryBasicMultilingualPlaneCharacterMatchesTheCodePageEncoder()
    {
        Encoding encoding = CodePagesEncodingProvider.Instance.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;
        int accepted = 0;
        for (int code = 0; code <= 0xFFFF; code++)
        {
            char character = (char)code;
            int[]? expected = Reference(encoding, character);
            QrSegment? actual = QrSegment.Kanji(character.ToString());
            if (expected == null)
            {
                Assert.Null(actual);
                continue;
            }

            Assert.NotNull(actual);
            accepted++;
            int value = 0;
            for (int i = 0; i < actual!.Bits.Count; i++)
            {
                value = (value << 1) | (actual.Bits[i] ? 1 : 0);
            }

            Assert.Equal(expected[0], value);
        }

        Assert.True(accepted > 6000);
    }
}
