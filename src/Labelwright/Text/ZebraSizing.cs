using System;
using Labelwright.Text.UserFonts;

namespace Labelwright.Text;

internal static class ZebraSizing
{
    public const int MaxDimension = 2000;

    private const int DefaultScalableDimension = 15;
    private const float ScalableCapHeightRatio = 0.68f;
    private const float ScalableBaselineRatio = 0.68f;
    private const float ScalableHorizontalScale = 0.93f;
    private const float BitmapCapHeightRatio = 0.78f;
    private const float BitmapBaselineRatio = 0.78f;
    private const float BitmapGlyphWidthRatio = 0.9f;
    private const float BitmapCoverageThreshold = 0.28f;

    private static readonly (int Height, int Width, int Gap)[] BitmapCells =
    {
        (9, 5, 1),
        (11, 7, 2),
        (18, 10, 2),
        (18, 10, 2),
        (28, 15, 5),
        (26, 13, 3),
        (60, 40, 8),
        (21, 13, 6),
    };

    public static LineStyle Resolve(char fontName, int heightDots, int widthDots)
    {
        var height = Math.Clamp(heightDots, 0, MaxDimension);
        var width = Math.Clamp(widthDots, 0, MaxDimension);
        if (fontName >= 'A' && fontName <= 'H')
        {
            return ResolveBitmap(fontName, height, width);
        }

        if (ExtendedFontSizing.IsProportionalBitmapFont(fontName))
        {
            return ExtendedFontSizing.Resolve(fontName, height, width);
        }

        return ResolveScalable(height, width);
    }

    public static (int Height, int Width, int Gap) BitmapCell(char fontName)
    {
        return BitmapCells[fontName - 'A'];
    }

    public static (int Magnification, int HorizontalMagnification) BitmapMagnification(char fontName, int heightDots, int widthDots)
    {
        var cell = BitmapCells[fontName - 'A'];
        var height = Math.Clamp(heightDots, 0, MaxDimension);
        var width = Math.Clamp(widthDots, 0, MaxDimension);
        var vertical = height > 0 ? Math.Max(1, (int)MathF.Round((float)height / cell.Height, MidpointRounding.AwayFromZero)) : 0;
        var horizontal = width > 0 ? Math.Max(1, (int)MathF.Round((float)width / cell.Width, MidpointRounding.AwayFromZero)) : 0;
        if (vertical == 0 && horizontal == 0)
        {
            return (1, 1);
        }

        if (vertical == 0)
        {
            vertical = horizontal;
        }

        if (horizontal == 0)
        {
            horizontal = vertical;
        }

        return (vertical, horizontal);
    }

    private static LineStyle ResolveScalable(int height, int width)
    {
        return ResolveScalable(EmbeddedFonts.Proportional, height, width);
    }

    internal static LineStyle ResolveScalable(TrueTypeFont? font, int height, int width)
    {
        if (height == 0 && width == 0)
        {
            height = DefaultScalableDimension;
            width = DefaultScalableDimension;
        }
        else if (height == 0)
        {
            height = width;
        }
        else if (width == 0)
        {
            width = height;
        }

        if (font == null)
        {
            return new LineStyle(null, 0, 0, 0, height, ScalableBaselineRatio);
        }

        var scaleY = ScalableCapHeightRatio * height / font.CapHeightUnits;
        var scaleX = scaleY * width / height * ScalableHorizontalScale;
        return new LineStyle(font, scaleX, scaleY, 0, height, ScalableBaselineRatio);
    }

    private static LineStyle ResolveBitmap(char fontName, int height, int width)
    {
        var cell = BitmapCells[fontName - 'A'];
        var (vertical, horizontal) = BitmapMagnification(fontName, height, width);
        var cellHeight = cell.Height * vertical;
        var cellAdvance = (cell.Width + cell.Gap) * horizontal;
        var font = EmbeddedFonts.Monospace;
        if (font == null)
        {
            return new LineStyle(null, 0, 0, cellAdvance, cellHeight, BitmapBaselineRatio);
        }

        var scaleY = BitmapCapHeightRatio * cellHeight / font.CapHeightUnits;
        var scaleX = BitmapGlyphWidthRatio * cellAdvance / font.ReferenceAdvanceUnits;
        return new LineStyle(font, scaleX, scaleY, cellAdvance, cellHeight, BitmapBaselineRatio, BitmapCoverageThreshold);
    }
}
