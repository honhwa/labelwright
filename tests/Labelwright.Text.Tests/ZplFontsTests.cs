using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Labelwright.Text;
using Xunit;

namespace Labelwright.Text.Tests;

public class ZplFontsTests
{
    private const string TurkishLetters = "İıĞğŞşÇçÖöÜü";

    [Fact]
    public void ScalableMaskHasConsistentGeometry()
    {
        var mask = ZplFonts.RenderLine('0', 30, 30, "HELLO");

        Assert.True(mask.Width > 30);
        Assert.True(mask.Height >= 30);
        Assert.InRange(mask.Baseline, 20, mask.Height);
        Assert.Equal(((mask.Width + 7) / 8) * mask.Height, mask.Bits.Length);
        Assert.True(MaskDump.HasInk(mask));
    }

    [Fact]
    public void CapitalHeightFollowsRequestedHeight()
    {
        var mask = ZplFonts.RenderLine('0', 50, 50, "H");
        var stride = (mask.Width + 7) / 8;
        var inkRows = Enumerable.Range(0, mask.Height)
            .Count(row => Enumerable.Range(0, stride).Any(column => mask.Bits[row * stride + column] != 0));

        Assert.InRange(inkRows, 33, 38);
    }

    [Theory]
    [InlineData('0', 20, 20, "ARAS KARGO İSTANBUL ğüşöç 0123456789")]
    [InlineData('0', 60, 30, "Test")]
    [InlineData('A', 9, 5, "Hello")]
    [InlineData('E', 28, 15, "12345")]
    [InlineData('G', 0, 0, "X")]
    [InlineData('0', 0, 0, "default")]
    public void MeasureEqualsRenderedWidth(char font, int height, int width, string text)
    {
        Assert.Equal(ZplFonts.RenderLine(font, height, width, text).Width, ZplFonts.MeasureLine(font, height, width, text));
    }

    [Fact]
    public void ExplicitWidthScalesHorizontally()
    {
        var natural = ZplFonts.MeasureLine('0', 30, 0, "HELLO WORLD");
        var same = ZplFonts.MeasureLine('0', 30, 30, "HELLO WORLD");
        var doubled = ZplFonts.MeasureLine('0', 30, 60, "HELLO WORLD");
        var half = ZplFonts.MeasureLine('0', 30, 15, "HELLO WORLD");

        Assert.Equal(natural, same);
        Assert.InRange(doubled / (double)same, 1.95, 2.05);
        Assert.InRange(half / (double)same, 0.45, 0.55);
    }

    [Fact]
    public void OnlyWidthGivenUsesItAsHeight()
    {
        Assert.Equal(ZplFonts.MeasureLine('0', 24, 24, "AB"), ZplFonts.MeasureLine('0', 0, 24, "AB"));
    }

    [Fact]
    public void TurkishLettersRenderDistinctNonEmptyGlyphs()
    {
        var seen = new HashSet<string>();
        foreach (var letter in TurkishLetters)
        {
            var mask = ZplFonts.RenderLine('0', 40, 40, letter.ToString());
            Assert.True(MaskDump.HasInk(mask), $"{letter} is blank");
            Assert.True(seen.Add(MaskDump.ToAscii(mask)), $"{letter} duplicates another glyph");
        }

        Assert.NotEqual(MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "I")), MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "İ")));
        Assert.NotEqual(MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "i")), MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "ı")));
        Assert.NotEqual(MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "g")), MaskDump.ToAscii(ZplFonts.RenderLine('0', 40, 40, "ğ")));
    }

    [Fact]
    public void TurkishLettersRenderInMonospaceFont()
    {
        foreach (var letter in TurkishLetters)
        {
            Assert.True(MaskDump.HasInk(ZplFonts.RenderLine('B', 22, 14, letter.ToString())), $"{letter} is blank");
        }
    }

    [Theory]
    [InlineData('A', 0, 0, 9, 6)]
    [InlineData('A', 9, 5, 9, 6)]
    [InlineData('A', 18, 10, 18, 12)]
    [InlineData('A', 27, 0, 27, 18)]
    [InlineData('A', 18, 5, 18, 6)]
    [InlineData('B', 11, 7, 11, 9)]
    [InlineData('C', 18, 10, 18, 12)]
    [InlineData('D', 36, 20, 36, 24)]
    [InlineData('E', 28, 15, 28, 20)]
    [InlineData('F', 26, 13, 26, 16)]
    [InlineData('G', 60, 40, 60, 48)]
    [InlineData('H', 21, 13, 21, 19)]
    public void BitmapFontCellMath(char font, int height, int width, int expectedHeight, int expectedAdvance)
    {
        var mask = ZplFonts.RenderLine(font, height, width, "AB");

        Assert.Equal(expectedAdvance * 2, mask.Width);
        Assert.Equal(expectedAdvance * 2, ZplFonts.MeasureLine(font, height, width, "AB"));
        Assert.True(mask.Height >= expectedHeight);
        Assert.True(MaskDump.HasInk(mask));
    }

    [Fact]
    public void BitmapGlyphsAreMonospaced()
    {
        Assert.Equal(ZplFonts.MeasureLine('A', 9, 5, "iiii"), ZplFonts.MeasureLine('A', 9, 5, "WWWW"));
    }

    [Fact]
    public void UnknownFontNameFallsBackToScalable()
    {
        Assert.Equal(MaskDump.ToAscii(ZplFonts.RenderLine('0', 30, 30, "Fallback")), MaskDump.ToAscii(ZplFonts.RenderLine('Z', 30, 30, "Fallback")));
    }

    [Fact]
    public void ControlCharactersAreSkipped()
    {
        Assert.Equal(ZplFonts.MeasureLine('0', 30, 30, "AB"), ZplFonts.MeasureLine('0', 30, 30, "A\n\t\r\u0001B"));
    }

    [Fact]
    public void MissingGlyphsNeverThrow()
    {
        var mask = ZplFonts.RenderLine('0', 30, 30, "a\u4E2D\uD83D\uDE00\uD800b");

        Assert.True(mask.Width > 0);
    }

    [Fact]
    public void EmptyTextProducesEmptyMask()
    {
        var mask = ZplFonts.RenderLine('0', 30, 30, "");

        Assert.Equal(0, mask.Width);
        Assert.Empty(mask.Bits);
    }

    [Fact]
    public void SizeClampsHold()
    {
        var huge = ZplFonts.RenderLine('0', int.MaxValue, int.MaxValue, "A");
        var negative = ZplFonts.RenderLine('0', -50, -50, "A");

        Assert.True(huge.Height <= 8192);
        Assert.True(huge.Width <= 16384);
        Assert.True(huge.Bits.Length <= 16384 * 8192 / 8);
        Assert.True(negative.Width > 0);
        Assert.Equal(ZplFonts.MeasureLine('0', 2000, 2000, "A"), ZplFonts.MeasureLine('0', 999999, 999999, "A"));
    }

    [Fact]
    public void TextLengthAndWidthClampsHold()
    {
        var longText = new string('W', 100000);
        var firstChunk = new string('W', 4096);

        Assert.Equal(ZplFonts.MeasureLine('0', 20, 20, firstChunk), ZplFonts.MeasureLine('0', 20, 20, longText));
        Assert.True(ZplFonts.MeasureLine('0', 200, 200, longText) <= 16384);
        var mask = ZplFonts.RenderLine('0', 20, 20, longText);
        Assert.True(mask.Width <= 16384);
    }

    [Fact]
    public void ConcurrentRenderingIsDeterministic()
    {
        var expected = MaskDump.ToAscii(ZplFonts.RenderLine('0', 30, 30, "Concurrent İĞ"));
        var failures = 0;
        Parallel.For(0, 200, i =>
        {
            var actual = MaskDump.ToAscii(ZplFonts.RenderLine(i % 2 == 0 ? '0' : '0', 30, 30, "Concurrent İĞ"));
            if (actual != expected)
            {
                System.Threading.Interlocked.Increment(ref failures);
            }
        });

        Assert.Equal(0, failures);
    }

    [Fact]
    public void EmbeddedFontResourcesUseExpectedNames()
    {
        Assert.NotEmpty(EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName));
        Assert.NotEmpty(EmbeddedFonts.ReadBytes(EmbeddedFonts.MonospaceResourceName));
        Assert.NotNull(EmbeddedFonts.Proportional);
        Assert.NotNull(EmbeddedFonts.Monospace);
    }

    [Fact]
    public void DumpsSamplesForVisualInspection()
    {
        var directory = MaskDump.SamplesDirectory();
        var sample = "ARAS KARGO İSTANBUL ğüşöç 0123456789";
        foreach (var (font, height, width) in new[] { ('0', 20, 0), ('0', 30, 0), ('0', 60, 0), ('0', 30, 20), ('A', 0, 0), ('B', 0, 0), ('D', 0, 0), ('E', 0, 0), ('H', 0, 0) })
        {
            var mask = ZplFonts.RenderLine(font, height, width, sample);
            var name = $"{font}-{height}-{width}";
            File.WriteAllText(Path.Combine(directory, name + ".txt"), MaskDump.ToAscii(mask));
            File.WriteAllBytes(Path.Combine(directory, name + ".pbm"), MaskDump.ToPbm(mask));
            Assert.True(MaskDump.HasInk(mask));
        }
    }
}
