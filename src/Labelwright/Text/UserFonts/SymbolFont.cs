using System;
using System.Text;

namespace Labelwright.Text.UserFonts;

internal static class SymbolFont
{
    public const int MaxSymbols = 256;

    public static string ExpandSymbols(ReadOnlySpan<char> symbolCodes)
    {
        var builder = new StringBuilder();
        var limit = Math.Min(symbolCodes.Length, MaxSymbols);
        for (var i = 0; i < limit; i++)
        {
            switch (char.ToUpperInvariant(symbolCodes[i]))
            {
                case 'A':
                    builder.Append('®');
                    break;
                case 'B':
                    builder.Append('©');
                    break;
                case 'C':
                    builder.Append('™');
                    break;
                case 'D':
                    builder.Append("UL");
                    break;
                case 'E':
                    builder.Append("CSA");
                    break;
            }
        }

        return builder.ToString();
    }

    public static GlyphMask RenderLine(int heightDots, int widthDots, ReadOnlySpan<char> symbolCodes)
    {
        return ZplFonts.RenderLine(Style(heightDots, widthDots), ExpandSymbols(symbolCodes));
    }

    public static int MeasureLine(int heightDots, int widthDots, ReadOnlySpan<char> symbolCodes)
    {
        return LineLayout.Layout(Style(heightDots, widthDots), ExpandSymbols(symbolCodes), null);
    }

    public static int NominalBaseline(int heightDots, int widthDots)
    {
        var style = Style(heightDots, widthDots);
        return (int)MathF.Round(style.CellHeight * style.BaselineRatio);
    }

    private static LineStyle Style(int heightDots, int widthDots)
    {
        var height = Math.Clamp(heightDots, 0, ZebraSizing.MaxDimension);
        var width = Math.Clamp(widthDots, 0, ZebraSizing.MaxDimension);
        return ZebraSizing.ResolveScalable(EmbeddedFonts.Proportional, height, width);
    }
}
