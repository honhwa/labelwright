namespace Labelwright.Text.UserFonts;

internal sealed class UserFontLimits
{
    public int MaxFontBytes { get; init; } = 8 * 1024 * 1024;

    public int MaxGlyphs { get; init; } = 30000;

    public int MaxFonts { get; init; } = 16;
}
