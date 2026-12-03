using System;
using Labelwright.Text;
using Labelwright.Text.Tests;
using Labelwright.Text.UserFonts;
using Xunit;

namespace Labelwright.Text.Tests;

public class ExtendedFontTests
{
    [Theory]
    [InlineData('P', 20)]
    [InlineData('Q', 28)]
    [InlineData('R', 35)]
    [InlineData('S', 40)]
    [InlineData('T', 48)]
    [InlineData('U', 59)]
    [InlineData('V', 80)]
    public void ProportionalBitmapFontsUseBaseHeight(char font, int baseHeight)
    {
        var mask = ZplFonts.RenderLine(font, 0, 0, "ARAS Ğ");

        Assert.True(mask.Height >= baseHeight);
        Assert.True(mask.Height < baseHeight * 1.5);
        Assert.True(MaskDump.HasInk(mask));
        Assert.Equal(mask.Width, ZplFonts.MeasureLine(font, 0, 0, "ARAS Ğ"));
    }

    [Fact]
    public void MagnificationFollowsRequestedSize()
    {
        Assert.Equal((2, 2), ExtendedFontSizing.Magnification('P', 40, 36));
        Assert.Equal((1, 1), ExtendedFontSizing.Magnification('P', 0, 0));
        Assert.Equal((3, 3), ExtendedFontSizing.Magnification('Q', 0, 72));
        Assert.Equal((2, 1), ExtendedFontSizing.Magnification('R', 70, 31));
        var single = ZplFonts.RenderLine('P', 20, 18, "HELLO");
        var doubled = ZplFonts.RenderLine('P', 40, 36, "HELLO");
        Assert.InRange(doubled.Width / (double)single.Width, 1.9, 2.1);
        Assert.InRange(doubled.Height / (double)single.Height, 1.9, 2.1);
    }

    [Fact]
    public void ProportionalBitmapFontsDifferFromFontZero()
    {
        Assert.NotEqual(ZplFonts.MeasureLine('0', 20, 20, "HELLO"), ZplFonts.MeasureLine('R', 0, 0, "HELLO"));
        Assert.NotEqual(MaskDump.ToAscii(ZplFonts.RenderLine('P', 0, 0, "Hi")), MaskDump.ToAscii(ZplFonts.RenderLine('V', 0, 0, "Hi")));
    }

    [Fact]
    public void ProportionalBitmapFontsAreProportional()
    {
        Assert.NotEqual(ZplFonts.MeasureLine('Q', 0, 0, "iiii"), ZplFonts.MeasureLine('Q', 0, 0, "WWWW"));
    }

    [Fact]
    public void FontsZeroAndAToHStayOnTheirOwnPaths()
    {
        Assert.Equal(ZplFonts.MeasureLine('0', 30, 30, "ABC"), ZplFonts.MeasureLine('0', 30, 30, "ABC"));
        Assert.Equal(ZplFonts.MeasureLine('0', 30, 30, "ABC"), ZplFonts.MeasureLine('Z', 30, 30, "ABC"));
        Assert.Equal(ZplFonts.MeasureLine('0', 30, 30, "ABC"), ZplFonts.MeasureLine('I', 30, 30, "ABC"));
        Assert.Equal(12, ZplFonts.MeasureLine('A', 0, 0, "AB"));
    }

    [Fact]
    public void SymbolFontExpandsCodes()
    {
        Assert.Equal("\u00AE\u00A9\u2122ULCSA", SymbolFont.ExpandSymbols("ABCDE"));
        Assert.Equal("\u00AE", SymbolFont.ExpandSymbols("aXz"));
        Assert.Equal("", SymbolFont.ExpandSymbols("xyz!"));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("C")]
    [InlineData("D")]
    [InlineData("E")]
    [InlineData("ABCDE")]
    public void SymbolFontRendersInk(string codes)
    {
        var mask = SymbolFont.RenderLine(40, 40, codes);

        Assert.True(MaskDump.HasInk(mask));
        Assert.Equal(mask.Width, SymbolFont.MeasureLine(40, 40, codes));
        Assert.True(mask.Height >= 40);
    }

    [Fact]
    public void SymbolFontScalesAndMatchesBaseline()
    {
        Assert.True(SymbolFont.MeasureLine(80, 80, "A") > SymbolFont.MeasureLine(40, 40, "A"));
        Assert.Equal(ZplFonts.NominalBaseline('0', 40, 40), SymbolFont.NominalBaseline(40, 40));
        Assert.Equal(0, SymbolFont.MeasureLine(40, 40, ""));
    }

    [Fact]
    public void ProportionalFontContainsSymbolGlyphs()
    {
        var font = EmbeddedFonts.Proportional!;

        Assert.NotEqual(0, font.GetGlyphIndex(0x00AE));
        Assert.NotEqual(0, font.GetGlyphIndex(0x00A9));
        Assert.NotEqual(0, font.GetGlyphIndex(0x2122));
    }
}
