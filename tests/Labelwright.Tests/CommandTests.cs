using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class CommandTests
{
    private const string Backslash = "\u005C";

    private static RenderResult Run(string zpl, RenderOptions? options = null, FakeTextEngine? text = null)
    {
        return ZplRenderer.Render(zpl, options, text ?? new FakeTextEngine(), new FakeBarcodeEngine());
    }

    private static RenderResult Run(string zpl, HookTextEngine text, RenderOptions? options = null)
    {
        return ZplRenderer.Render(zpl, options, text, new FakeBarcodeEngine());
    }

    [Fact]
    public void CommentCommandIgnoresEverythingUpToTheNextCaret()
    {
        RenderResult result = Run("^XA^PW20^LL20^FX comment with ~JS and ~DGx inside^FO0,0^GB4,4,4^FS^XZ");
        Assert.Empty(result.Warnings);
        Assert.True(result.Labels[0].IsBlack(0, 0));
    }

    [Fact]
    public void ChangeCaretSwitchesTheFormatPrefix()
    {
        RenderResult result = Run("^XA^PW20^LL20^CC#" + "#FO0,0#GB4,4,4#FS#XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void ChangeCaretAsAControlCommandWorksOutsideALabel()
    {
        RenderResult result = Run("~CC#" + "#XA#PW20#LL20#FO0,0#GB4,4,4#FS#XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void ChangeTildeSwitchesTheControlPrefix()
    {
        RenderResult result = Run("^XA^PW20^LL20^CT@^FO0,0^GB4,4,4^FS@JS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.IgnoredPrinterControl && w.Command == "~JS");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void ChangeDelimiterSwitchesTheParameterSeparator()
    {
        RenderResult result = Run("^XA^PW20^LL20^CD;^FO3;3^GB4;4;4^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(3, 3));
        Assert.True(image.IsBlack(6, 6));
        Assert.False(image.IsBlack(2, 2));
        Assert.False(image.IsBlack(7, 7));
    }

    [Theory]
    [InlineData("^CC5")]
    [InlineData("^CC ")]
    [InlineData("^CCA")]
    [InlineData("^CT^")]
    [InlineData("^CD^")]
    [InlineData("^CD,")]
    public void ReservedCharactersCannotBecomePrefixesOrDelimiters(string command)
    {
        RenderResult result = Run("^XA^PW20^LL20" + command + "^FO0,0^GB4,4,4^FS^XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void RejectedPrefixIsReported()
    {
        RenderResult result = Run("^XA^PW20^LL20^CC5^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.ClampedValue && w.Command == "^CC");
    }

    [Fact]
    public void FieldVariableBehavesLikeFieldData()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW60^LL20^FO0,0^A0N,10,10^FVab^FS^XZ", null, text);
        Assert.Equal(new[] { "ab" }, text.RenderedLines);
    }

    [Fact]
    public void VerticalFieldDirectionStacksCharacters()
    {
        var text = new FakeTextEngine();
        RenderResult result = Run("^XA^PW40^LL40^FO0,0^A0N,10,10^FPV,2^FDab^FS^XZ", null, text);
        LabelImage image = result.Labels[0];
        Assert.Equal(new[] { "a", "b" }, text.RenderedLines);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(9, 9));
        Assert.False(image.IsBlack(0, 10));
        Assert.False(image.IsBlack(0, 11));
        Assert.True(image.IsBlack(0, 12));
        Assert.True(image.IsBlack(9, 21));
        Assert.False(image.IsBlack(10, 0));
    }

    [Fact]
    public void HorizontalFieldGapSpacesCharacters()
    {
        RenderResult result = Run("^XA^PW60^LL20^FO0,0^A0N,10,10^FPH,5^FDab^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(9, 0));
        Assert.False(image.IsBlack(10, 0));
        Assert.False(image.IsBlack(14, 0));
        Assert.True(image.IsBlack(15, 0));
        Assert.True(image.IsBlack(24, 9));
    }

    [Fact]
    public void ReverseFieldDirectionPrintsCharactersInReverseOrder()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW60^LL20^FO0,0^A0N,10,10^FPR^FDabc^FS^XZ", null, text);
        Assert.Equal(new[] { "c", "b", "a" }, text.RenderedLines);
    }

    [Fact]
    public void FieldParameterDoesNotLeakIntoTheNextField()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW60^LL60^FO0,0^A0N,10,10^FPV^FDab^FS^FO0,30^A0N,10,10^FDcd^FS^XZ", null, text);
        Assert.Equal(new[] { "a", "b", "cd" }, text.RenderedLines);
    }

    [Fact]
    public void TextBlockWrapsAndClipsToItsHeight()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW100^LL100^FO0,0^A0N,10,10^TBN,30,20^FDabc def ghi^FS^XZ", null, text);
        Assert.Equal(new[] { "abc", "def" }, text.RenderedLines);
    }

    [Fact]
    public void TextBlockOrientationRotatesTheBlock()
    {
        RenderResult result = Run("^XA^PW100^LL100^FO50,10^A0N,10,10^TBR,30,20^FDab^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(50, 10));
        Assert.True(image.IsBlack(59, 29));
        Assert.False(image.IsBlack(60, 10));
    }

    private static List<string> BlockLines(string blockCommand, string data)
    {
        var text = new FakeTextEngine();
        Run($"^XA^PW400^LL200^FO0,0{blockCommand}^A0N,10,10^FD{data}^FS^XZ", null, text);
        return text.RenderedLines;
    }

    [Fact]
    public void BlockSoftHyphenBreaksWordsWithAHyphen()
    {
        Assert.Equal(new[] { "ab-", "cdef", "gh" }, BlockLines("^FB40,5,0,L", "ab" + Backslash + "(*)cdefgh"));
    }

    [Fact]
    public void BlockSoftHyphenIsInvisibleWhenTheWordFits()
    {
        Assert.Equal(new[] { "abcdef" }, BlockLines("^FB200,5,0,L", "ab" + Backslash + "(*)cd" + Backslash + "(*)ef"));
    }

    [Fact]
    public void BlockSoftHyphenFillsTheCurrentLineBeforeWrapping()
    {
        Assert.Equal(new[] { "xx ab-", "cdef" }, BlockLines("^FB60,5,0,L", "xx ab" + Backslash + "(*)cdef"));
    }

    [Fact]
    public void BlockBackslashEscapes()
    {
        Assert.Equal(new[] { "a" + Backslash + "b", "c" }, BlockLines("^FB200,5,0,L", "a" + Backslash + Backslash + "b" + Backslash + "&c"));
    }

    [Fact]
    public void BlockEscapesAreLiteralOutsideBlocks()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW200^LL50^FO0,0^A0N,10,10^FDa" + Backslash + "&b^FS^XZ", null, text);
        Assert.Equal(new[] { "a" + Backslash + "&b" }, text.RenderedLines);
    }

    [Fact]
    public void JustificationParameterRightAlignsTextOnTheOrigin()
    {
        RenderResult result = Run("^XA^PW120^LL30^FO100,0,1^A0N,10,10^FDab^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(80, 0));
        Assert.True(image.IsBlack(99, 9));
        Assert.False(image.IsBlack(79, 0));
        Assert.False(image.IsBlack(100, 0));
    }

    [Fact]
    public void JustificationParameterAppliesToTypesetFields()
    {
        RenderResult result = Run("^XA^PW120^LL30^FT100,10,1^A0N,10,10^FDab^FS^XZ");
        Assert.True(result.Labels[0].IsBlack(80, 2));
        Assert.False(result.Labels[0].IsBlack(100, 2));
    }

    [Fact]
    public void FieldOrientationDefaultJustificationIsUsedWhenAFieldGivesNone()
    {
        RenderResult result = Run("^XA^PW120^LL30^FWN,1^FO100,0^A0N,10,10^FDab^FS^FO100,15,0^A0N,10,10^FDab^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(80, 0));
        Assert.True(image.IsBlack(100, 15));
        Assert.False(image.IsBlack(99, 15));
    }

    [Fact]
    public void AutoJustificationBehavesLikeLeftForLeftToRightText()
    {
        RenderResult result = Run("^XA^PW120^LL30^FO10,0,2^A0N,10,10^FDab^FS^XZ");
        Assert.True(result.Labels[0].IsBlack(10, 0));
    }

    [Fact]
    public void LabelTopShiftsEverythingDown()
    {
        RenderResult result = Run("^XA^PW20^LL40^LT20^FO0,0^GB4,4,4^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(0, 20));
        Assert.False(image.IsBlack(0, 0));
    }

    [Fact]
    public void PrintMirrorFlipsTheLabelHorizontally()
    {
        RenderResult result = Run("^XA^PW20^LL10^PMY^FO0,0^GB4,4,4^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(19, 0));
        Assert.True(image.IsBlack(16, 3));
        Assert.False(image.IsBlack(0, 0));
        Assert.False(image.IsBlack(15, 0));
    }

    [Fact]
    public void PrintMirrorCombinesWithInvertedOrientation()
    {
        RenderResult result = Run("^XA^PW20^LL10^PMY^POI^FO0,0^GB4,4,4^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(0, 9));
        Assert.False(image.IsBlack(19, 0));
    }

    [Fact]
    public void MillimetreUnitsScaleByTheDensity()
    {
        RenderResult result = Run("^XA^PW60^LL60^MUM^FO1,1^GB2,2,2^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(8, 8));
        Assert.True(image.IsBlack(23, 23));
        Assert.False(image.IsBlack(24, 24));
        Assert.False(image.IsBlack(7, 8));
    }

    [Fact]
    public void InchUnitsAcceptDecimals()
    {
        RenderResult result = Run("^XA^PW60^LL60^MUI^FO0.1,0.1^GB0.05,0.05,0.05^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(20, 20));
        Assert.True(image.IsBlack(29, 29));
        Assert.False(image.IsBlack(30, 30));
        Assert.False(image.IsBlack(19, 20));
    }

    [Fact]
    public void DotUnitsWithDensityConversionScaleCoordinates()
    {
        RenderResult result = Run("^XA^PW60^LL60^MUD,150,300^FO5,5^GB5,5,5^FS^XZ");
        LabelImage image = result.Labels[0];
        Assert.True(image.IsBlack(10, 10));
        Assert.True(image.IsBlack(19, 19));
        Assert.False(image.IsBlack(20, 20));
    }

    [Fact]
    public void UnitsCanBeResetToDots()
    {
        RenderResult result = Run("^XA^PW60^LL60^MUM^MUD^FO5,5^GB5,5,5^FS^XZ");
        Assert.True(result.Labels[0].IsBlack(5, 5));
        Assert.False(result.Labels[0].IsBlack(10, 10));
    }

    [Fact]
    public void UnitsApplyToLabelSizeCommands()
    {
        RenderResult result = Run("^XA^MUM^PW10^LL5^XZ");
        Assert.Equal(80, result.Labels[0].Width);
        Assert.Equal(40, result.Labels[0].Height);
    }

    [Fact]
    public void ResolutionModeBDoublesTheDots()
    {
        RenderResult result = Run("^XA^PW60^LL60^JMB^FO5,5^GB5,5,5^FS^XZ");
        Assert.True(result.Labels[0].IsBlack(10, 10));
        Assert.True(result.Labels[0].IsBlack(19, 19));
        Assert.False(result.Labels[0].IsBlack(20, 20));
    }

    [Fact]
    public void SerializationRendersTheFirstValue()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW100^LL20^FO0,0^A0N,10,10^SN0001,1,Y^FS^FO0,10^A0N,10,10^FDAB123^SFAA%%%^FS^XZ", null, text);
        Assert.Equal(new[] { "0001", "AB123" }, text.RenderedLines);
    }

    private static string RenderClock(string field, DateTime? clock = null, string prefix = "")
    {
        var text = new FakeTextEngine();
        var options = new RenderOptions { FixedClock = clock ?? new DateTime(2026, 12, 3, 14, 5, 9) };
        Run("^XA^PW600^LL20" + prefix + "^FO0,0^A0N,10,10" + field + "^FS^XZ", options, text);
        return text.RenderedLines[0];
    }

    [Fact]
    public void ClockIndicatorsAreReplacedWithTheFixedClock()
    {
        Assert.Equal("2026-12-03", RenderClock("^FC%^FD%Y-%m-%d"));
        Assert.Equal("14:05:09 PM", RenderClock("^FC%^FD%H:%M:%S %p"));
        Assert.Equal("Thu Thursday Dec December", RenderClock("^FC%^FD%a %A %b %B"));
        Assert.Equal("337 4 48 48 26 02", RenderClock("^FC%^FD%j %w %U %W %y %I"));
    }

    [Fact]
    public void ClockIndicatorsAreLiteralWithoutFieldClock()
    {
        Assert.Equal("%Y", RenderClock("^FD%Y"));
    }

    [Fact]
    public void UnknownClockCodesStayLiteral()
    {
        Assert.Equal("%q 2026", RenderClock("^FC%^FD%q %Y"));
    }

    [Fact]
    public void ClockIndicatorsCanBeChanged()
    {
        Assert.Equal("2026 %Y", RenderClock("^FC#,$,@^FD#Y %Y"));
    }

    [Fact]
    public void SecondaryClockUsesItsOffset()
    {
        Assert.Equal("01 2027", RenderClock("^FC%,{,#^FD{m {Y", null, "^SO2,1,0,0,0,0,0"));
        Assert.Equal("04 2026", RenderClock("^FC%,{,#^FD#d #Y", null, "^SO3,0,1,0,0,0,0"));
    }

    [Fact]
    public void ClockOffsetsAreBoundedAndNeverThrow()
    {
        RenderClock("^FC%^FD%Y", null, "^SO2,99999,99999,99999,99999,99999,99999");
        RenderClock("^FC%,{^FD{Y", null, "^SO2,-99999,-99999,-99999,-99999,-99999,-99999");
    }

    [Fact]
    public void SystemClockIsUsedWhenNoFixedClockIsGiven()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW200^LL20^FO0,0^A0N,10,10^FC%^FD%Y^FS^XZ", null, text);
        Assert.Equal(4, text.RenderedLines[0].Length);
        Assert.True(int.Parse(text.RenderedLines[0]) >= 2024);
    }

    [Fact]
    public void FontAliasResolvesThroughTheTextEngineHook()
    {
        var text = new HookTextEngine();
        text.Fonts["E:ARIAL.TTF"] = 'W';
        RenderResult result = Run("^XA^PW100^LL50^CWQ,E:ARIAL.TTF^FO0,0^AQN,20,10^FDa^FS^XZ", text);
        Assert.Equal('W', text.RenderedFonts[0].Font);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void UnresolvableFontAliasFallsBackWithAWarning()
    {
        var text = new HookTextEngine();
        RenderResult result = Run("^XA^PW100^LL50^CWQ,E:MISSING.TTF^FO0,0^AQN,20,10^FDa^FS^XZ", text);
        Assert.Equal('0', text.RenderedFonts[0].Font);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.UnsupportedFont && w.Command == "^A");
    }

    [Fact]
    public void FontAliasMayOverrideABuiltInLetterAndFallBackToIt()
    {
        var text = new HookTextEngine();
        RenderResult result = Run("^XA^PW100^LL50^CWA,E:MISSING.TTF^FO0,0^AAN,20,10^FDa^FS^XZ", text);
        Assert.Equal('A', text.RenderedFonts[0].Font);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.UnsupportedFont);
    }

    [Fact]
    public void InvalidFontAliasIsIgnored()
    {
        RenderResult result = Run("^XA^PW100^LL50^CW,^CW#,E:X.TTF^XZ");
        Assert.Equal(2, result.Warnings.Count(w => w.Kind == WarningKind.ClampedValue && w.Command == "^CW"));
    }

    [Fact]
    public void FontAliasAppliesToTheDefaultFontCommand()
    {
        var text = new HookTextEngine();
        text.Fonts["E:ARIAL.TTF"] = 'W';
        Run("^XA^PW100^LL50^CWQ,E:ARIAL.TTF^CFQ,20,10^FO0,0^FDa^FS^XZ", text);
        Assert.Equal(('W', 20, 10), text.RenderedFonts[0]);
    }

    [Fact]
    public void FontFileFieldFontUsesTheHook()
    {
        var text = new HookTextEngine();
        text.Fonts["E:ARIAL.TTF"] = 'W';
        RenderResult result = Run("^XA^PW100^LL50^FO0,0^A@N,30,15,E:ARIAL.TTF^FDa^FS^XZ", text);
        Assert.Equal(('W', 30, 15), text.RenderedFonts[0]);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void UnresolvableFontFileFallsBackToFontZeroWithAWarning()
    {
        var text = new HookTextEngine();
        RenderResult result = Run("^XA^PW100^LL50^FO0,0^A@N,30,15,E:NONE.TTF^FDa^FS^XZ", text);
        Assert.Equal(('0', 30, 15), text.RenderedFonts[0]);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.UnsupportedFont && w.Command == "^A");
    }

    [Fact]
    public void FontFileFieldFontWithoutParametersFallsBack()
    {
        var text = new HookTextEngine();
        RenderResult result = Run("^XA^PW100^LL50^FO0,0^A@^FDa^FS^XZ", text);
        Assert.Equal('0', text.RenderedFonts[0].Font);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void FontsTheEngineSupportsProduceNoWarning()
    {
        var text = new HookTextEngine { ExtendedFonts = true };
        RenderResult result = Run("^XA^PW100^LL50^FO0,0^APN,30,15^FDa^FS^XZ", text);
        Assert.Equal('P', text.RenderedFonts[0].Font);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void CodePageHookReceivesTheSelectedNumber()
    {
        var text = new HookTextEngine { CodePageDecoder = page => page == 13 ? "Z" : null };
        Run("^XA^PW100^LL50^CI13^FO0,0^A0N,10,10^FH^FD_41^FS^XZ", text);
        Assert.Equal(13, text.LastCodePage);
        Assert.Equal(new[] { "Z" }, text.RenderedLines);
    }

    [Fact]
    public void DefaultCodePageBehaviourIsLatinOneAndUtf8()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW100^LL50^CI0^FO0,0^A0N,10,10^FH^FD_DC^FS^XZ", null, text);
        Assert.Equal("\u00DC", text.RenderedLines[0]);
        text = new FakeTextEngine();
        Run("^XA^PW100^LL50^CI28^FO0,0^A0N,10,10^FH^FD_C3_9C^FS^XZ", null, text);
        Assert.Equal("\u00DC", text.RenderedLines[0]);
    }

    [Fact]
    public void CharacterSetRemappingChangesHexBytes()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW100^LL50^CI0,65,66^FO0,0^A0N,10,10^FH^FD_41_42^FS^XZ", null, text);
        Assert.Equal(new[] { "BB" }, text.RenderedLines);
    }

    [Fact]
    public void CharacterSetRemappingIsResetByTheNextSelection()
    {
        var text = new FakeTextEngine();
        Run("^XA^PW100^LL50^CI0,65,66^CI0^FO0,0^A0N,10,10^FH^FD_41^FS^XZ", null, text);
        Assert.Equal(new[] { "A" }, text.RenderedLines);
    }

    [Fact]
    public void DownloadObjectsAreAcceptedWithAWarning()
    {
        RenderResult outside = Run("~DYR:IMG.PNG,B,P,4,0,abcd^XA^PW10^LL10^XZ");
        Assert.Contains(outside.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "~DY");
        Assert.Single(outside.Labels);

        RenderResult inside = Run("^XA^PW10^LL10^DYR:IMG.PNG,B,P,4,0,abcd^XZ");
        Assert.Contains(inside.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "^DY");
    }

    [Fact]
    public void FontDownloadsAreReportedAsUnsupported()
    {
        RenderResult result = Run("~DTE:FONT.TTF,100,abc^XA^PW10^LL10^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "~DT");
    }

    public static IEnumerable<object[]> IgnoredControls()
    {
        foreach (var entry in Labelwright.Zpl.CommandCatalog.All.Where(e => e.Support == Labelwright.Zpl.CommandSupport.IgnoredPrinterControl))
        {
            yield return new object[] { entry.Name };
        }
    }

    [Theory]
    [MemberData(nameof(IgnoredControls))]
    public void EveryCatalogedPrinterControlIsIgnoredWithoutAnUnsupportedWarning(string name)
    {
        RenderResult result = Run((name.StartsWith("~") ? name + "1" : "^XA^PW8^LL8" + name + "1,2^XZ"));
        Assert.DoesNotContain(result.Warnings, w => w.Kind == WarningKind.Unsupported);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.IgnoredPrinterControl && w.Command == name);
    }

    public static IEnumerable<object[]> UnsupportedEntries()
    {
        foreach (var entry in Labelwright.Zpl.CommandCatalog.All.Where(e => e.Support == Labelwright.Zpl.CommandSupport.Unsupported))
        {
            yield return new object[] { entry.Name };
        }
    }

    [Theory]
    [MemberData(nameof(UnsupportedEntries))]
    public void EveryCatalogedUnsupportedCommandIsReported(string name)
    {
        RenderResult result = Run("^XA^PW8^LL8" + name + "1,2^XZ" + (name.StartsWith("~") ? string.Empty : string.Empty));
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == name);
    }

    private static string Crc(string text)
    {
        int crc = 0;
        foreach (char c in text)
        {
            crc ^= c << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
            }

            crc &= 0xFFFF;
        }

        return crc.ToString("X4");
    }

    private static string Z64(string hex)
    {
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            byte[] bytes = Encoding.ASCII.GetBytes(hex);
            zlib.Write(bytes, 0, bytes.Length);
        }

        return Convert.ToBase64String(buffer.ToArray());
    }

    [Fact]
    public void Z64DataWithAValidCrcDecodesWithoutWarnings()
    {
        string body = Z64("FF00FF00");
        RenderResult result = Run("^XA^PW64^LL32^FO0,0^GFA,4,4,2,:Z64:" + body + ":" + Crc(body) + "^FS^XZ");
        Assert.Empty(result.Warnings);
        Assert.True(result.Labels[0].IsBlack(7, 1));
        Assert.False(result.Labels[0].IsBlack(8, 0));
    }

    [Fact]
    public void B64DataWithAValidCrcDecodesWithoutWarnings()
    {
        string body = Convert.ToBase64String(Encoding.ASCII.GetBytes("FF00FF00"));
        RenderResult result = Run("^XA^PW64^LL32^FO0,0^GFA,4,4,2,:B64:" + body + ":" + Crc(body) + "^FS^XZ");
        Assert.Empty(result.Warnings);
        Assert.True(result.Labels[0].IsBlack(0, 0));
    }

    [Fact]
    public void WrongCrcIsReportedButTheGraphicIsStillDecoded()
    {
        string body = Z64("FF00FF00");
        RenderResult result = Run("^XA^PW64^LL32^FO0,0^GFA,4,4,2,:Z64:" + body + ":0000^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.InvalidData && w.Command == "^GF");
        Assert.True(result.Labels[0].IsBlack(0, 0));
    }

    [Fact]
    public void CompressedBinaryFormatIsReportedAsPlainBinary()
    {
        RenderResult result = Run("^XA^PW64^LL32^FO0,0^GFC,2,2,1,ab^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.InvalidData && w.Command == "^GF");
    }

    [Fact]
    public void GraphicFieldTypeBDecodesRawBytes()
    {
        RenderResult result = Run("^XA^PW64^LL32^FO0,0^GFB,2,2,1," + (char)0xF0 + (char)0x0F + "^FS^XZ");
        Assert.True(result.Labels[0].IsBlack(0, 0));
        Assert.True(result.Labels[0].IsBlack(7, 1));
        Assert.False(result.Labels[0].IsBlack(4, 0));
    }

    [Fact]
    public void ReversePrintsAndClampsDoNotConfuseWarnings()
    {
        RenderResult result = Run("^XA^PW20^LL20^LRY^FO0,0^GB4,4,4^FS^LRN^XZ");
        Assert.Empty(result.Warnings);
    }
}
