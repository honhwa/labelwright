using System;
using Labelwright.Text;
using Xunit;

namespace Labelwright.Text.Tests;

public class CorruptFontTests
{
    private const string Probe = "ARAS KARGO İSTANBUL ğüşöç Éé 0123456789 Жф αβ";

    [Fact]
    public void PristineFontsParse()
    {
        Assert.True(TrueTypeFont.TryParse(EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName), out var proportional));
        Assert.True(TrueTypeFont.TryParse(EmbeddedFonts.ReadBytes(EmbeddedFonts.MonospaceResourceName), out var monospace));
        Assert.NotNull(proportional);
        Assert.NotNull(monospace);
        Assert.NotEqual(0, proportional!.GetGlyphIndex('İ'));
        Assert.NotEqual(0, proportional.GetGlyphIndex('Ж'));
        Assert.NotEqual(0, proportional.GetGlyphIndex('α'));
        Assert.NotEqual(0, monospace!.GetGlyphIndex('ş'));
    }

    [Theory]
    [InlineData(EmbeddedFonts.ProportionalResourceName, 1)]
    [InlineData(EmbeddedFonts.MonospaceResourceName, 2)]
    public void MutatedFontsNeverThrow(string resource, int seed)
    {
        var original = EmbeddedFonts.ReadBytes(resource);
        var random = new Random(seed);
        var parsed = 0;
        for (var variant = 0; variant < 400; variant++)
        {
            var data = (byte[])original.Clone();
            var mutations = 1 + random.Next(24);
            var region = variant % 3 == 0 ? Math.Min(data.Length, 600) : data.Length;
            for (var i = 0; i < mutations; i++)
            {
                data[random.Next(region)] = (byte)random.Next(256);
            }

            if (variant % 7 == 0)
            {
                Array.Resize(ref data, random.Next(data.Length));
            }

            if (!TrueTypeFont.TryParse(data, out var font) || font == null)
            {
                continue;
            }

            parsed++;
            Exercise(font);
        }

        Assert.True(parsed > 0);
    }

    [Fact]
    public void TruncatedFontsNeverThrow()
    {
        var original = EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName);
        for (var length = 0; length < original.Length; length += original.Length / 97)
        {
            var data = new byte[length];
            Array.Copy(original, data, length);
            if (TrueTypeFont.TryParse(data, out var font) && font != null)
            {
                Exercise(font);
            }
        }
    }

    [Fact]
    public void GarbageIsRejected()
    {
        var random = new Random(7);
        for (var i = 0; i < 100; i++)
        {
            var data = new byte[random.Next(0, 4096)];
            random.NextBytes(data);
            Assert.False(TrueTypeFont.TryParse(data, out _));
        }

        Assert.False(TrueTypeFont.TryParse(Array.Empty<byte>(), out _));
    }

    [Fact]
    public void SelfReferencingCompositeStaysBounded()
    {
        var original = EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName);
        var random = new Random(99);
        for (var variant = 0; variant < 200; variant++)
        {
            var data = (byte[])original.Clone();
            for (var i = 0; i < 64; i++)
            {
                data[random.Next(data.Length / 2, data.Length)] = (byte)random.Next(256);
            }

            if (TrueTypeFont.TryParse(data, out var font) && font != null)
            {
                Exercise(font);
            }
        }
    }

    private static void Exercise(TrueTypeFont font)
    {
        var proportional = new LineStyle(font, 0.03f, 0.03f, 0, 30, 0.8f);
        var fixedPitch = new LineStyle(font, 0.02f, 0.02f, 12, 18, 0.82f);
        ZplFonts.RenderLine(proportional, Probe);
        ZplFonts.RenderLine(fixedPitch, Probe);
        for (var glyph = 0; glyph < Math.Min(font.GlyphCount, 3000); glyph++)
        {
            font.GetOutline(glyph);
            font.GetAdvanceUnits(glyph);
        }
    }
}
