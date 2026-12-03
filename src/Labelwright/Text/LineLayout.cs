using System;
using System.Collections.Generic;

namespace Labelwright.Text;

internal readonly record struct PlacedGlyph(GlyphOutline Outline, float PenX);

internal static class LineLayout
{
    public const int MaxTextLength = 4096;
    public const int MaxMaskWidth = 16384;

    public static int Layout(in LineStyle style, ReadOnlySpan<char> text, List<PlacedGlyph>? placed)
    {
        var limit = Math.Min(text.Length, MaxTextLength);
        var pen = 0f;
        for (var i = 0; i < limit && pen < MaxMaskWidth; i++)
        {
            var codePoint = text[i];
            if (char.IsHighSurrogate(text[i]) && i + 1 < limit && char.IsLowSurrogate(text[i + 1]))
            {
                var combined = char.ConvertToUtf32(text[i], text[i + 1]);
                i++;
                pen = Advance(style, combined, pen, placed);
                continue;
            }

            if (IsSkipped(codePoint))
            {
                continue;
            }

            pen = Advance(style, codePoint == ' ' ? ' ' : codePoint, pen, placed);
        }

        return Math.Min(MaxMaskWidth, (int)MathF.Ceiling(pen - 0.001f));
    }

    private static float Advance(in LineStyle style, int codePoint, float pen, List<PlacedGlyph>? placed)
    {
        var font = style.Font;
        if (font == null)
        {
            return pen + MathF.Max(1f, style.CellHeight * 0.5f);
        }

        var glyph = font.GetGlyphIndex(codePoint);
        if (placed != null && codePoint != ' ')
        {
            var outline = font.GetOutline(glyph);
            if (!outline.IsEmpty)
            {
                placed.Add(new PlacedGlyph(outline, pen));
            }
        }

        var advance = style.FixedAdvance > 0 ? style.FixedAdvance : font.GetAdvanceUnits(glyph) * style.ScaleX;
        return pen + advance;
    }

    private static bool IsSkipped(int codePoint)
    {
        return codePoint < 0x20 || (codePoint >= 0x7F && codePoint <= 0x9F) || (codePoint >= 0x200B && codePoint <= 0x200F) || codePoint == 0xFEFF;
    }
}
