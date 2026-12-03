using System;

namespace Labelwright.Text.UserFonts;

internal static class ExtendedFontSizing
{
    private static readonly (int Height, int Width)[] ProportionalCells =
    {
        (20, 18),
        (28, 24),
        (35, 31),
        (40, 35),
        (48, 42),
        (59, 53),
        (80, 71),
    };

    public static bool IsProportionalBitmapFont(char fontName)
    {
        return fontName >= 'P' && fontName <= 'V';
    }

    public static (int Height, int Width) BaseCell(char fontName)
    {
        return ProportionalCells[fontName - 'P'];
    }

    public static (int Vertical, int Horizontal) Magnification(char fontName, int heightDots, int widthDots)
    {
        var cell = BaseCell(fontName);
        var height = Math.Clamp(heightDots, 0, ZebraSizing.MaxDimension);
        var width = Math.Clamp(widthDots, 0, ZebraSizing.MaxDimension);
        var vertical = height > 0 ? Math.Max(1, (int)MathF.Round((float)height / cell.Height, MidpointRounding.AwayFromZero)) : 0;
        var horizontal = width > 0 ? Math.Max(1, (int)MathF.Round((float)width / cell.Width, MidpointRounding.AwayFromZero)) : 0;
        if (vertical == 0 && horizontal == 0)
        {
            return (1, 1);
        }

        return (vertical == 0 ? horizontal : vertical, horizontal == 0 ? vertical : horizontal);
    }

    public static LineStyle Resolve(char fontName, int heightDots, int widthDots)
    {
        var cell = BaseCell(fontName);
        var (vertical, horizontal) = Magnification(fontName, heightDots, widthDots);
        return ZebraSizing.ResolveScalable(EmbeddedFonts.Proportional, cell.Height * vertical, cell.Height * horizontal);
    }
}
