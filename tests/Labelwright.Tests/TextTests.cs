using System.Collections.Generic;
using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class TextTests
{
    private static MonoCanvas Draw(string body, out FakeTextEngine engine, int width = 200, int height = 100)
    {
        engine = new FakeTextEngine();
        return TestSupport.Render(TestSupport.Label(body, width, height), null, engine);
    }

    [Fact]
    public void FieldOriginPlacesTheTopLeftOfTheText()
    {
        MonoCanvas canvas = Draw("^FO10,10^A0N,20,10^FDAB^FS", out FakeTextEngine engine);
        TestSupport.AssertBlack(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 29, 29);
        TestSupport.AssertWhite(canvas, 30, 10);
        TestSupport.AssertWhite(canvas, 10, 9);
        Assert.Equal(new[] { "AB" }, engine.RenderedLines);
        Assert.Equal(('0', 20, 10), engine.RenderedFonts[0]);
    }

    [Fact]
    public void FieldTypesetPlacesTheBaselineOnTheOrigin()
    {
        MonoCanvas canvas = Draw("^FT10,50^A0N,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 10, 34);
        TestSupport.AssertBlack(canvas, 19, 53);
        TestSupport.AssertWhite(canvas, 10, 33);
        TestSupport.AssertWhite(canvas, 10, 54);
    }

    [Fact]
    public void BitmapFontLetterAndOrientationAreParsed()
    {
        Draw("^FO0,0^ABN,30,15^FDx^FS", out FakeTextEngine engine);
        Assert.Equal(('B', 30, 15), engine.RenderedFonts[0]);
    }

    [Fact]
    public void RotatedTextTurnsClockwiseAroundTheOrigin()
    {
        MonoCanvas canvas = Draw("^FO50,10^A0R,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 50, 10);
        TestSupport.AssertBlack(canvas, 69, 19);
        TestSupport.AssertWhite(canvas, 70, 10);
        TestSupport.AssertWhite(canvas, 49, 10);
        TestSupport.AssertWhite(canvas, 50, 20);
    }

    [Fact]
    public void InvertedTextTurnsHalfAroundTheOrigin()
    {
        MonoCanvas canvas = Draw("^FO50,30^A0I,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 50, 30);
        TestSupport.AssertBlack(canvas, 59, 49);
        TestSupport.AssertWhite(canvas, 60, 30);
        TestSupport.AssertWhite(canvas, 49, 30);
        TestSupport.AssertWhite(canvas, 50, 50);
    }

    [Fact]
    public void ReadFromBottomTextTurnsCounterClockwise()
    {
        MonoCanvas canvas = Draw("^FO50,30^A0B,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 50, 30);
        TestSupport.AssertBlack(canvas, 69, 39);
        TestSupport.AssertWhite(canvas, 50, 40);
        TestSupport.AssertWhite(canvas, 49, 30);
        TestSupport.AssertWhite(canvas, 50, 29);
    }

    [Fact]
    public void FieldOrientationSetsTheDefault()
    {
        MonoCanvas canvas = Draw("^FWR^FO50,10^A0,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 69, 19);
        TestSupport.AssertWhite(canvas, 59, 29);
        canvas = Draw("^FWR^FO50,10^A0N,20,10^FDA^FS", out _);
        TestSupport.AssertBlack(canvas, 59, 29);
        TestSupport.AssertWhite(canvas, 69, 19);
    }

    [Fact]
    public void ChangeFontSetsTheDefaultFont()
    {
        Draw("^CFB,24,12^FO0,0^FDhi^FS", out FakeTextEngine engine);
        Assert.Equal(('B', 24, 12), engine.RenderedFonts[0]);
    }

    [Fact]
    public void FieldFontOverridesTheDefaultForOneField()
    {
        Draw("^CFB,24,12^FO0,0^A0N,40,20^FDone^FS^FO0,50^FDtwo^FS", out FakeTextEngine engine);
        Assert.Equal(('0', 40, 20), engine.RenderedFonts[0]);
        Assert.Equal(('B', 24, 12), engine.RenderedFonts[1]);
    }

    [Fact]
    public void FontWithoutSizeFallsBackToTheDefaultSize()
    {
        Draw("^CFA,30,15^FO0,0^A0N^FDone^FS", out FakeTextEngine engine);
        Assert.Equal(('0', 30, 15), engine.RenderedFonts[0]);
    }

    [Fact]
    public void FontWithHeightOnlyLeavesWidthUnspecified()
    {
        Draw("^FO0,0^A0N,44^FDone^FS", out FakeTextEngine engine);
        Assert.Equal(('0', 44, 0), engine.RenderedFonts[0]);
    }

    [Fact]
    public void BuiltInDefaultFontIsBitmapFontA()
    {
        Draw("^FO0,0^FDone^FS", out FakeTextEngine engine);
        Assert.Equal(('A', 9, 5), engine.RenderedFonts[0]);
    }

    [Fact]
    public void HexEscapesAreDecodedWhenEnabled()
    {
        Draw("^FO0,0^FH^FDA_41B_5f_zz^FS", out FakeTextEngine engine);
        Assert.Equal("AAB__zz", engine.RenderedLines[0]);
    }

    [Fact]
    public void HexEscapesAreLiteralWithoutFieldHex()
    {
        Draw("^FO0,0^FDA_41B^FS", out FakeTextEngine engine);
        Assert.Equal("A_41B", engine.RenderedLines[0]);
    }

    [Fact]
    public void HexIndicatorIsConfigurable()
    {
        Draw("^FO0,0^FH\\^FDA\\42_41^FS", out FakeTextEngine engine);
        Assert.Equal("AB_41", engine.RenderedLines[0]);
    }

    [Fact]
    public void Utf8HexSequencesDecodeWithCharacterSet28()
    {
        Draw("^CI28^FO0,0^FH^FD_C3_9C_c3_a7^FS", out FakeTextEngine engine);
        Assert.Equal("Üç", engine.RenderedLines[0]);
    }

    [Fact]
    public void NonUtf8CharacterSetDecodesHexAsLatin1()
    {
        Draw("^CI0^FO0,0^FH^FD_DC^FS", out FakeTextEngine engine);
        Assert.Equal("Ü", engine.RenderedLines[0]);
    }

    [Fact]
    public void InvalidUtf8HexNeverThrows()
    {
        ZplRenderer.RenderPng("^XA^CI28^FO0,0^FH^FD_FF_FE_C3_^FS^XZ");
    }

    [Fact]
    public void ControlCharactersAreStripped()
    {
        Draw("^FO0,0^FDa\r\nb\tc\u0000d^FS", out FakeTextEngine engine);
        Assert.Equal("abcd", engine.RenderedLines[0]);
    }

    [Fact]
    public void LoneSurrogatesAreReplaced()
    {
        Draw("^FO0,0^FDa\uD800b^FS", out FakeTextEngine engine);
        Assert.Equal("a?b", engine.RenderedLines[0]);
    }

    private static List<string> Lines(string blockCommand, string data)
    {
        Draw($"^FO0,0{blockCommand}^A0N,10,10^FD{data}^FS", out FakeTextEngine engine, 400, 200);
        return engine.RenderedLines;
    }

    [Fact]
    public void BlockWrapsAtWordBoundaries()
    {
        Assert.Equal(new[] { "aaa bbb", "ccc ddd" }, Lines("^FB100,5,0,L", "aaa bbb ccc ddd"));
    }

    [Fact]
    public void BlockHonoursForcedLineBreaks()
    {
        Assert.Equal(new[] { "ab", "cd", "ef" }, Lines("^FB200,5,0,L", "ab\\&cd\\&ef"));
    }

    [Fact]
    public void BlockDropsLinesBeyondTheMaximum()
    {
        Assert.Equal(new[] { "aaa bbb" }, Lines("^FB100,1,0,L", "aaa bbb ccc ddd"));
        Assert.Equal(new[] { "aaa bbb", "ccc ddd" }, Lines("^FB100,2,0,L", "aaa bbb ccc ddd eee"));
    }

    [Fact]
    public void BlockBreaksOverlongWords()
    {
        Assert.Equal(new[] { "abc", "def", "gh" }, Lines("^FB30,5,0,L", "abcdefgh"));
    }

    [Fact]
    public void BlockWithZeroWidthIsASingleLine()
    {
        Assert.Equal(new[] { "aaa bbb ccc" }, Lines("^FB0,5,0,L", "aaa bbb ccc"));
    }

    [Fact]
    public void BlockLineSpacingAddsToTheLinePitch()
    {
        MonoCanvas canvas = Draw("^FO0,0^FB100,3,5,L^A0N,10,10^FDab\\&cd^FS", out _);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertWhite(canvas, 0, 10);
        TestSupport.AssertWhite(canvas, 0, 14);
        TestSupport.AssertBlack(canvas, 0, 15);
        TestSupport.AssertBlack(canvas, 19, 24);
    }

    [Theory]
    [InlineData("L", 0)]
    [InlineData("C", 15)]
    [InlineData("R", 30)]
    public void BlockJustificationShiftsLines(string justify, int expectedOffset)
    {
        MonoCanvas canvas = Draw($"^FO0,0^FB100,2,0,{justify}^A0N,10,10^FDaaa bbb ccc ddd^FS", out _);
        TestSupport.AssertBlack(canvas, expectedOffset, 10);
        TestSupport.AssertBlack(canvas, expectedOffset + 69, 19);
        if (expectedOffset > 0)
        {
            TestSupport.AssertWhite(canvas, expectedOffset - 1, 10);
        }
    }

    [Fact]
    public void JustifiedBlockSpreadsWordsToBothEdges()
    {
        MonoCanvas canvas = Draw("^FO0,0^FB100,2,0,J^A0N,10,10^FDaa bb cc dd^FS", out _);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 99, 0);
        TestSupport.AssertWhite(canvas, 65, 0);
        TestSupport.AssertBlack(canvas, 85, 0);
        TestSupport.AssertBlack(canvas, 0, 10);
        TestSupport.AssertWhite(canvas, 25, 10);
    }

    [Fact]
    public void HangingIndentShiftsContinuationLines()
    {
        MonoCanvas canvas = Draw("^FO0,0^FB100,3,0,L,20^A0N,10,10^FDaaa bbb ccc^FS", out FakeTextEngine engine);
        Assert.Equal(new[] { "aaa bbb", "ccc" }, engine.RenderedLines);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertWhite(canvas, 19, 10);
        TestSupport.AssertBlack(canvas, 20, 10);
    }

    [Fact]
    public void BlockDoesNotLeakIntoNextField()
    {
        Draw("^FO0,0^FB30,5,0,L^A0N,10,10^FDabcdef^FS^FO0,100^A0N,10,10^FDabcdef^FS", out FakeTextEngine engine);
        Assert.Equal(new[] { "abc", "def", "abcdef" }, engine.RenderedLines);
    }

    [Fact]
    public void BlockWithTypesetStartsFirstBaselineOnTheOrigin()
    {
        MonoCanvas canvas = Draw("^FT0,50^FB100,2,0,L^A0N,10,10^FDab\\&cd^FS", out _);
        TestSupport.AssertBlack(canvas, 0, 42);
        TestSupport.AssertWhite(canvas, 0, 41);
        TestSupport.AssertBlack(canvas, 0, 52);
    }

    [Fact]
    public void HugeFontsAreSkippedInsteadOfAllocated()
    {
        var engine = new FakeTextEngine();
        TestSupport.Render(TestSupport.Label("^FO0,0^A0N,2000,2000^FD" + new string('x', 5000) + "^FS"), null, engine);
        Assert.Empty(engine.RenderedLines);
    }
}
