using System;
using System.Linq;
using Labelwright.Text;
using Xunit;

namespace Labelwright.Tests;

public class TextWiringTests
{
    private static byte[] Proportional() => EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName);

    private static RenderResult Render(string body, RenderOptions? options = null)
    {
        return ZplRenderer.Render("^XA^PW400^LL120" + body + "^XZ", options);
    }

    private static byte[] Pixels(RenderResult result)
    {
        return result.Labels[0].Bits.ToArray();
    }

    [Fact]
    public void RegisteredFontIsUsedByUserFontCommand()
    {
        var options = new RenderOptions();
        Assert.Equal(FontRegistrationStatus.Registered, options.RegisterFont("E:BRAND.TTF", Proportional()));
        RenderResult user = Render("^FO10,10^A@N,40,40,E:BRAND.TTF^FDHello 123^FS", options);
        RenderResult builtIn = Render("^FO10,10^A0N,40,40^FDHello 123^FS");
        Assert.Empty(user.Warnings);
        Assert.Equal(Pixels(builtIn), Pixels(user));
    }

    [Fact]
    public void FontNamesResolveByFileNameAndIgnoreCase()
    {
        var options = new RenderOptions();
        options.RegisterFont("E:BRAND.TTF", Proportional());
        RenderResult user = Render("^FO10,10^A@N,40,40,brand.ttf^FDHello^FS", options);
        Assert.Empty(user.Warnings);
        Assert.Equal(Pixels(Render("^FO10,10^A0N,40,40^FDHello^FS")), Pixels(user));
    }

    [Fact]
    public void AliasedFontLetterResolvesThroughTheRegistry()
    {
        var options = new RenderOptions();
        options.RegisterFont("E:BRAND.TTF", Proportional());
        RenderResult user = Render("^CWQ,E:BRAND.TTF^FO10,10^AQN,40,40^FDHello^FS", options);
        Assert.Empty(user.Warnings);
        Assert.Equal(Pixels(Render("^FO10,10^A0N,40,40^FDHello^FS")), Pixels(user));
    }

    [Fact]
    public void FontRegisteredByLetterReplacesTheBuiltInLetter()
    {
        var options = new RenderOptions();
        Assert.Equal(FontRegistrationStatus.Registered, options.RegisterFont('X', Proportional()));
        RenderResult user = Render("^FO10,10^AXN,40,40^FDHello^FS", options);
        Assert.Empty(user.Warnings);
        Assert.Equal(Pixels(Render("^FO10,10^A0N,40,40^FDHello^FS")), Pixels(user));
    }

    [Fact]
    public void LetterAssignedToANamedFontIsUsed()
    {
        var options = new RenderOptions();
        options.RegisterFont("E:BRAND.TTF", Proportional());
        Assert.True(options.AssignFontLetter('Y', "E:BRAND.TTF"));
        Assert.False(options.AssignFontLetter('Y', "E:MISSING.TTF"));
        RenderResult user = Render("^FO10,10^AYN,40,40^FDHello^FS", options);
        Assert.Empty(user.Warnings);
        Assert.Equal(Pixels(Render("^FO10,10^A0N,40,40^FDHello^FS")), Pixels(user));
    }

    [Fact]
    public void UnknownUserFontWarnsAndFallsBackToFontZero()
    {
        RenderResult result = Render("^FO10,10^A@N,40,40,E:NOPE.TTF^FDHello^FS");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.UnsupportedFont);
        Assert.Equal(Pixels(Render("^FO10,10^A0N,40,40^FDHello^FS")), Pixels(result));
    }

    [Fact]
    public void BadFontDataIsReportedWithoutThrowing()
    {
        var options = new RenderOptions();
        Assert.Equal(FontRegistrationStatus.Empty, options.RegisterFont("A.TTF", new byte[3]));
        Assert.Equal(FontRegistrationStatus.Malformed, options.RegisterFont("B.TTF", new byte[200]));
        Assert.Equal(FontRegistrationStatus.InvalidName, options.RegisterFont(string.Empty, Proportional()));
        Assert.Equal(FontRegistrationStatus.InvalidName, options.RegisterFont('!', Proportional()));
        Assert.False(options.RemoveFont("B.TTF"));
    }

    [Fact]
    public void RegisteredFontsDoNotLeakBetweenOptionsInstances()
    {
        var first = new RenderOptions();
        first.RegisterFont("E:BRAND.TTF", Proportional());
        RenderResult other = Render("^FO10,10^A@N,40,40,E:BRAND.TTF^FDHello^FS", new RenderOptions());
        Assert.Contains(other.Warnings, w => w.Kind == WarningKind.UnsupportedFont);
    }

    [Fact]
    public void HexBytesAreDecodedWithTheSelectedZebraCodePage()
    {
        RenderResult hex = Render("^CI13^FO10,10^A0N,40,40^FH^FD_E9^FS");
        RenderResult direct = Render("^CI28^FO10,10^A0N,40,40^FDÚ^FS");
        Assert.Equal(Pixels(direct), Pixels(hex));
    }

    [Fact]
    public void Utf8HexBytesAreCombined()
    {
        RenderResult hex = Render("^CI28^FO10,10^A0N,40,40^FH^FD_C3_9C^FS");
        RenderResult direct = Render("^CI28^FO10,10^A0N,40,40^FDÜ^FS");
        Assert.Equal(Pixels(direct), Pixels(hex));
    }

    [Fact]
    public void RemapPairsApplyToHexBytes()
    {
        RenderResult mapped = Render("^CI13,65,66^FO10,10^A0N,40,40^FH^FD_41^FS");
        RenderResult plain = Render("^CI13^FO10,10^A0N,40,40^FDB^FS");
        Assert.Equal(Pixels(plain), Pixels(mapped));
    }

    [Fact]
    public void DoubleByteAsianSetsWarnAndFallBackToUtf8()
    {
        RenderResult result = Render("^CI15^FO10,10^A0N,40,40^FH^FD_C3_9C^FS");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "^CI");
        Assert.Equal(Pixels(Render("^CI28^FO10,10^A0N,40,40^FDÜ^FS")), Pixels(result));
    }

    [Theory]
    [InlineData('P')]
    [InlineData('Q')]
    [InlineData('R')]
    [InlineData('S')]
    [InlineData('T')]
    [InlineData('U')]
    [InlineData('V')]
    public void ExtendedBitmapFontsDrawWithoutWarnings(char font)
    {
        RenderResult result = Render($"^FO10,10^A{font}N,40,30^FDLabel 123^FS");
        Assert.Empty(result.Warnings);
        Assert.Contains(Pixels(result), b => b != 0);
    }

    [Fact]
    public void SymbolFontDrawsTheRegisteredSign()
    {
        RenderResult result = Render("^FO10,10^GSN,40,40^FDA^FS");
        Assert.Empty(result.Warnings);
        Assert.Contains(Pixels(result), b => b != 0);
        RenderResult unknown = Render("^FO10,10^GSN,40,40^FDZ^FS");
        Assert.Contains(unknown.Warnings, w => w.Kind == WarningKind.InvalidData);
    }
}
