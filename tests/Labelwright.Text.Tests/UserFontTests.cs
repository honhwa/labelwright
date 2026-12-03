using System;
using System.Threading.Tasks;
using Labelwright.Text;
using Labelwright.Text.UserFonts;
using Xunit;

namespace Labelwright.Text.Tests;

public class UserFontTests
{
    private static byte[] Proportional() => EmbeddedFonts.ReadBytes(EmbeddedFonts.ProportionalResourceName);

    private static byte[] Monospace() => EmbeddedFonts.ReadBytes(EmbeddedFonts.MonospaceResourceName);

    [Fact]
    public void RegisteredEmbeddedFontRendersLikeFontZero()
    {
        var registry = new UserFontRegistry();

        var result = registry.Register("E:ARIAL.TTF", Proportional());

        Assert.True(result.Succeeded);
        Assert.True(registry.TryGet("E:ARIAL.TTF", out var font));
        var expected = ZplFonts.RenderLine('0', 30, 20, "ARAS İĞŞ 123");
        var actual = font!.RenderLine(30, 20, "ARAS İĞŞ 123");
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        Assert.Equal(expected.Baseline, actual.Baseline);
        Assert.Equal(expected.Bits, actual.Bits);
        Assert.Equal(actual.Width, font.MeasureLine(30, 20, "ARAS İĞŞ 123"));
        Assert.Equal(ZplFonts.NominalBaseline('0', 30, 20), font.NominalBaseline(30, 20));
    }

    [Fact]
    public void LookupIsCaseInsensitiveAndFallsBackToFileName()
    {
        var registry = new UserFontRegistry();
        registry.Register("E:Arial.ttf", Proportional());

        Assert.True(registry.TryGet("e:arial.ttf", out _));
        Assert.True(registry.TryGet("R:ARIAL.TTF", out _));
        Assert.True(registry.TryGet("ARIAL.TTF", out _));
        Assert.False(registry.TryGet("E:OTHER.TTF", out _));
        Assert.False(registry.TryGet("", out _));
    }

    [Fact]
    public void LetterRegistrationAndAssignment()
    {
        var registry = new UserFontRegistry();
        Assert.True(registry.RegisterLetter('e', Monospace()).Succeeded);
        Assert.True(registry.TryGetLetter('E', out var letterFont));
        Assert.NotNull(letterFont);

        registry.Register("E:MONO.TTF", Monospace());
        Assert.True(registry.AssignLetter('f', "E:MONO.TTF"));
        Assert.True(registry.TryGetLetter('F', out _));
        Assert.False(registry.AssignLetter('f', "E:MISSING.TTF"));
        Assert.False(registry.AssignLetter('!', "E:MONO.TTF"));
        Assert.False(registry.RegisterLetter('#', Monospace()).Succeeded);
        Assert.False(registry.TryGetLetter('G', out _));
    }

    [Fact]
    public void RegistriesAreIndependent()
    {
        var first = new UserFontRegistry();
        var second = new UserFontRegistry();
        first.Register("E:ONE.TTF", Proportional());

        Assert.True(first.TryGet("E:ONE.TTF", out _));
        Assert.False(second.TryGet("E:ONE.TTF", out _));
        Assert.Equal(0, second.Count);
    }

    [Fact]
    public void DataIsCopiedAtRegistration()
    {
        var registry = new UserFontRegistry();
        var bytes = Proportional();
        registry.Register("E:COPY.TTF", bytes);
        registry.TryGet("E:COPY.TTF", out var font);
        var before = font!.RenderLine(30, 30, "Copy");

        Array.Clear(bytes);

        Assert.Equal(before.Bits, font.RenderLine(30, 30, "Copy").Bits);
    }

    [Fact]
    public void LimitViolationsReturnStatuses()
    {
        var registry = new UserFontRegistry(new UserFontLimits { MaxFonts = 2, MaxFontBytes = 300000, MaxGlyphs = 1200 });

        Assert.Equal(FontRegistrationStatus.Registered, registry.Register("E:A.TTF", Proportional()).Status);
        Assert.Equal(FontRegistrationStatus.Registered, registry.Register("E:B.TTF", Monospace()).Status);
        Assert.Equal(FontRegistrationStatus.TooManyFonts, registry.Register("E:C.TTF", Proportional()).Status);
        Assert.Equal(FontRegistrationStatus.Registered, registry.Register("E:A.TTF", Proportional()).Status);
        Assert.Equal(2, registry.Count);

        var small = new UserFontRegistry(new UserFontLimits { MaxFontBytes = 1000 });
        Assert.Equal(FontRegistrationStatus.TooLarge, small.Register("E:X.TTF", Proportional()).Status);

        var fewGlyphs = new UserFontRegistry(new UserFontLimits { MaxGlyphs = 100 });
        Assert.Equal(FontRegistrationStatus.TooManyGlyphs, fewGlyphs.Register("E:X.TTF", Proportional()).Status);
        Assert.Equal(0, fewGlyphs.Count);
    }

    [Fact]
    public void BadInputReturnsStatusesWithoutThrowing()
    {
        var registry = new UserFontRegistry();
        var collection = new byte[200];
        "ttcf"u8.CopyTo(collection);
        var cff = new byte[200];
        "OTTO"u8.CopyTo(cff);
        var garbage = new byte[500];
        new Random(5).NextBytes(garbage);

        Assert.Equal(FontRegistrationStatus.InvalidName, registry.Register("", Proportional()).Status);
        Assert.Equal(FontRegistrationStatus.InvalidName, registry.Register("E:A\nB.TTF", Proportional()).Status);
        Assert.Equal(FontRegistrationStatus.InvalidName, registry.Register(new string('A', 100), Proportional()).Status);
        Assert.Equal(FontRegistrationStatus.Empty, registry.Register("E:A.TTF", ReadOnlySpan<byte>.Empty).Status);
        Assert.Equal(FontRegistrationStatus.UnsupportedCollection, registry.Register("E:A.TTF", collection).Status);
        Assert.Equal(FontRegistrationStatus.UnsupportedOutlines, registry.Register("E:A.TTF", cff).Status);
        Assert.Equal(FontRegistrationStatus.Malformed, registry.Register("E:A.TTF", garbage).Status);
        Assert.Equal(0, registry.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void MutatedAndTruncatedBuffersNeverThrow(int seed)
    {
        var original = seed == 1 ? Proportional() : Monospace();
        var random = new Random(seed * 77);
        var registry = new UserFontRegistry();
        var registered = 0;
        for (var variant = 0; variant < 300; variant++)
        {
            var data = (byte[])original.Clone();
            var mutations = 1 + random.Next(30);
            var region = variant % 3 == 0 ? 700 : data.Length;
            for (var i = 0; i < mutations; i++)
            {
                data[random.Next(region)] = (byte)random.Next(256);
            }

            if (variant % 5 == 0)
            {
                Array.Resize(ref data, random.Next(data.Length));
            }

            var result = registry.Register("E:FUZZ.TTF", data);
            if (!result.Succeeded)
            {
                continue;
            }

            registered++;
            Assert.True(registry.TryGet("E:FUZZ.TTF", out var font));
            var mask = font!.RenderLine(24, 24, "ARAS İĞŞ ğüşöç 0123 Жф");
            Assert.Equal(mask.Width, font.MeasureLine(24, 24, "ARAS İĞŞ ğüşöç 0123 Жф"));
        }

        Assert.True(registered > 0);
    }

    [Fact]
    public void ConcurrentUseIsSafe()
    {
        var registry = new UserFontRegistry(new UserFontLimits { MaxFonts = 8 });
        var bytes = Proportional();
        var failures = 0;
        Parallel.For(0, 64, i =>
        {
            var name = "E:F" + (i % 6) + ".TTF";
            registry.Register(name, bytes);
            if (registry.TryGet(name, out var font))
            {
                if (font!.MeasureLine(20, 20, "Test") <= 0)
                {
                    System.Threading.Interlocked.Increment(ref failures);
                }
            }
        });

        Assert.Equal(0, failures);
        Assert.True(registry.Count <= 6);
    }

    [Fact]
    public void RemoveDropsTheFont()
    {
        var registry = new UserFontRegistry();
        registry.Register("E:A.TTF", Proportional());

        Assert.True(registry.Remove("e:a.ttf"));
        Assert.False(registry.TryGet("E:A.TTF", out _));
        Assert.False(registry.Remove("E:A.TTF"));
    }

    [Fact]
    public void ClampsApplyToUserFonts()
    {
        var registry = new UserFontRegistry();
        registry.Register("E:A.TTF", Proportional());
        registry.TryGet("E:A.TTF", out var font);

        var mask = font!.RenderLine(int.MaxValue, int.MaxValue, "A");

        Assert.True(mask.Height <= 8192);
        Assert.True(mask.Width <= 16384);
    }
}
