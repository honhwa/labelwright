using System;
using System.Collections.Generic;

namespace Labelwright.Text;

internal static class ZplFonts
{
    private const int MaxMaskHeight = 8192;

    public static GlyphMask RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return RenderLine(ZebraSizing.Resolve(NormalizeFontName(fontName), heightDots, widthDots), text);
    }

    internal static GlyphMask RenderLine(in LineStyle style, ReadOnlySpan<char> text)
    {
        var placed = RentPlacedList();
        try
        {
            return RenderPlaced(style, text, placed);
        }
        finally
        {
            ReleasePlacedList(placed);
        }
    }

    private static GlyphMask RenderPlaced(in LineStyle style, ReadOnlySpan<char> text, List<PlacedGlyph> placed)
    {
        var width = LineLayout.Layout(style, text, placed);

        var nominalBaseline = (int)MathF.Round(style.CellHeight * style.BaselineRatio);
        var nominalBelow = Math.Max(style.CellHeight - nominalBaseline, 0);
        var above = 0;
        var below = 0;
        foreach (var glyph in placed)
        {
            above = Math.Max(above, (int)MathF.Ceiling(Math.Clamp(glyph.Outline.MaxY * style.ScaleY, 0, MaxMaskHeight)));
            below = Math.Max(below, (int)MathF.Ceiling(Math.Clamp(-glyph.Outline.MinY * style.ScaleY, 0, MaxMaskHeight)));
        }

        var baseline = Math.Max(nominalBaseline, above);
        var height = Math.Min(baseline + Math.Max(nominalBelow, below), MaxMaskHeight);
        baseline = Math.Min(baseline, height);

        var mask = new GlyphMask { Width = width, Height = height, Baseline = baseline };
        if (width == 0 || height == 0)
        {
            return mask;
        }

        using var edges = new EdgeList();
        foreach (var glyph in placed)
        {
            OutlineFlattener.Emit(glyph.Outline, glyph.PenX, baseline, style.ScaleX, style.ScaleY, edges);
        }

        mask.Bits = ScanlineFiller.Fill(edges, width, height, style.CoverageThreshold);
        return mask;
    }

    public static int NominalBaseline(char fontName, int heightDots, int widthDots)
    {
        var style = ZebraSizing.Resolve(NormalizeFontName(fontName), heightDots, widthDots);
        return (int)MathF.Round(style.CellHeight * style.BaselineRatio);
    }

    public static int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        var style = ZebraSizing.Resolve(NormalizeFontName(fontName), heightDots, widthDots);
        return LineLayout.Layout(style, text, null);
    }

    [ThreadStatic]
    private static List<PlacedGlyph>? spareList;

    private static List<PlacedGlyph> RentPlacedList()
    {
        var list = spareList ?? new List<PlacedGlyph>();
        spareList = null;
        list.Clear();
        return list;
    }

    private static void ReleasePlacedList(List<PlacedGlyph> list)
    {
        list.Clear();
        if (list.Capacity <= 512)
        {
            spareList = list;
        }
    }

    private static char NormalizeFontName(char fontName)
    {
        return (fontName >= 'A' && fontName <= 'H') || (fontName >= 'P' && fontName <= 'V') ? fontName : '0';
    }
}
