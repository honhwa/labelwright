using System;

namespace Labelwright.Text.UserFonts;

internal sealed class UserFont
{
    internal UserFont(string name, TrueTypeFont font)
    {
        Name = name;
        Font = font;
    }

    public string Name { get; }

    internal TrueTypeFont Font { get; }

    public GlyphMask RenderLine(int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return ZplFonts.RenderLine(Style(heightDots, widthDots), text);
    }

    public int MeasureLine(int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return LineLayout.Layout(Style(heightDots, widthDots), text, null);
    }

    public int NominalBaseline(int heightDots, int widthDots)
    {
        var style = Style(heightDots, widthDots);
        return (int)MathF.Round(style.CellHeight * style.BaselineRatio);
    }

    private LineStyle Style(int heightDots, int widthDots)
    {
        var height = Math.Clamp(heightDots, 0, ZebraSizing.MaxDimension);
        var width = Math.Clamp(widthDots, 0, ZebraSizing.MaxDimension);
        return ZebraSizing.ResolveScalable(Font, height, width);
    }
}
