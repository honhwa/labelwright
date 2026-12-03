using Labelwright.Text.UserFonts;
using System;

namespace Labelwright;

public enum DensityPreset
{
    Dpmm6 = 6,
    Dpmm8 = 8,
    Dpmm12 = 12,
    Dpmm24 = 24,
}

public sealed class RenderOptions
{
    private const double MillimetresPerInch = 25.4;

    public int Dpmm { get; set; } = 8;

    public int WidthDots { get; set; } = 812;

    public int HeightDots { get; set; } = 1218;

    public double? LabelWidthMillimetres { get; set; }

    public double? LabelHeightMillimetres { get; set; }

    public DateTime? FixedClock { get; set; }

    public int MaxWidthDots { get; set; } = 4096;

    public int MaxHeightDots { get; set; } = 8192;

    public long MaxTotalPixels { get; set; } = 16_000_000;

    public int MaxLabels { get; set; } = 100;

    public int MaxInputLength { get; set; } = 4_194_304;

    public int MaxFieldsPerLabel { get; set; } = 2_000;

    public int MaxFieldDataLength { get; set; } = 16_384;

    public int MaxGraphicBytes { get; set; } = 1_048_576;

    public long MaxWorkUnits { get; set; } = 400_000_000;

    public TimeSpan MaxRenderTime { get; set; } = TimeSpan.FromSeconds(3);

    public int MaxWarnings { get; set; } = 200;

    public int MaxStoredFormats { get; set; } = 32;

    public int MaxStoredFormatBytes { get; set; } = 262_144;

    public int MaxStoredGraphics { get; set; } = 32;

    public int MaxStoredGraphicBytes { get; set; } = 2_097_152;

    public int MaxFieldVariables { get; set; } = 1_000;

    public long MaxResultBytes { get; set; } = 134_217_728;

    public void SetDensity(DensityPreset preset)
    {
        Dpmm = (int)preset;
    }

    public void SetLabelSizeDots(int width, int height)
    {
        WidthDots = width;
        HeightDots = height;
        LabelWidthMillimetres = null;
        LabelHeightMillimetres = null;
    }

    public void SetLabelSizeMillimetres(double width, double height)
    {
        LabelWidthMillimetres = width;
        LabelHeightMillimetres = height;
    }

    public void SetLabelSizeInches(double width, double height)
    {
        LabelWidthMillimetres = width * MillimetresPerInch;
        LabelHeightMillimetres = height * MillimetresPerInch;
    }

    internal UserFontRegistry UserFonts { get; private set; } = new UserFontRegistry();

    public FontRegistrationStatus RegisterFont(string name, ReadOnlySpan<byte> trueTypeData)
    {
        ArgumentNullException.ThrowIfNull(name);
        return UserFonts.Register(name, trueTypeData).Status;
    }

    public FontRegistrationStatus RegisterFont(char letter, ReadOnlySpan<byte> trueTypeData)
    {
        return UserFonts.RegisterLetter(letter, trueTypeData).Status;
    }

    public bool AssignFontLetter(char letter, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return UserFonts.AssignLetter(letter, name);
    }

    public bool RemoveFont(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return UserFonts.Remove(name);
    }

    internal RenderOptions Normalized()
    {
        var copy = new RenderOptions
        {
            Dpmm = Math.Clamp(Dpmm, 1, 48),
            MaxWidthDots = Math.Clamp(MaxWidthDots, 1, 65_535),
            MaxHeightDots = Math.Clamp(MaxHeightDots, 1, 65_535),
            MaxTotalPixels = Math.Clamp(MaxTotalPixels, 1, 1L << 30),
            MaxLabels = Math.Clamp(MaxLabels, 1, 100_000),
            MaxInputLength = Math.Clamp(MaxInputLength, 0, 1 << 28),
            MaxFieldsPerLabel = Math.Clamp(MaxFieldsPerLabel, 1, 1_000_000),
            MaxFieldDataLength = Math.Clamp(MaxFieldDataLength, 0, 1 << 24),
            MaxGraphicBytes = Math.Clamp(MaxGraphicBytes, 0, 1 << 26),
            MaxWorkUnits = Math.Clamp(MaxWorkUnits, 1, long.MaxValue / 4),
            MaxRenderTime = MaxRenderTime,
            MaxWarnings = Math.Clamp(MaxWarnings, 0, 100_000),
            MaxStoredFormats = Math.Clamp(MaxStoredFormats, 0, 10_000),
            MaxStoredFormatBytes = Math.Clamp(MaxStoredFormatBytes, 0, 1 << 26),
            MaxStoredGraphics = Math.Clamp(MaxStoredGraphics, 0, 10_000),
            MaxStoredGraphicBytes = Math.Clamp(MaxStoredGraphicBytes, 0, 1 << 28),
            MaxFieldVariables = Math.Clamp(MaxFieldVariables, 0, 100_000),
            MaxResultBytes = Math.Clamp(MaxResultBytes, 0, 1L << 33),
            FixedClock = FixedClock,
            UserFonts = UserFonts,
        };
        copy.WidthDots = Math.Clamp(DotsFromMillimetres(LabelWidthMillimetres, copy.Dpmm, WidthDots), 1, copy.MaxWidthDots);
        copy.HeightDots = Math.Clamp(DotsFromMillimetres(LabelHeightMillimetres, copy.Dpmm, HeightDots), 1, copy.MaxHeightDots);
        return copy;
    }

    private static int DotsFromMillimetres(double? millimetres, int dpmm, int fallback)
    {
        if (millimetres is not double value || !double.IsFinite(value))
        {
            return fallback;
        }

        return (int)Math.Clamp(Math.Round(value * dpmm), 1, 1_000_000);
    }
}
