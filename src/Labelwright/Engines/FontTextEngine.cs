using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Text;
using Labelwright.Text.Encodings;
using Labelwright.Text.UserFonts;

namespace Labelwright.Engines;

internal sealed class FontTextEngine : ITextEngine
{
    private const char FirstResolvedFont = '\uE000';

    private readonly UserFontRegistry? registry;
    private readonly List<UserFont> resolved = new List<UserFont>();

    public FontTextEngine()
    {
    }

    public FontTextEngine(UserFontRegistry? registry)
    {
        this.registry = registry;
    }

    public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        GlyphMask glyphs = TryUserFont(fontName, out UserFont? userFont)
            ? userFont!.RenderLine(heightDots, widthDots, text)
            : ZplFonts.RenderLine(fontName, heightDots, widthDots, text);
        if (glyphs == null || glyphs.Width <= 0 || glyphs.Height <= 0)
        {
            return null;
        }

        return new MonoMask(glyphs.Width, glyphs.Height, glyphs.Bits, glyphs.Baseline);
    }

    public int NominalBaseline(char fontName, int heightDots, int widthDots)
    {
        return TryUserFont(fontName, out UserFont? userFont)
            ? userFont!.NominalBaseline(heightDots, widthDots)
            : ZplFonts.NominalBaseline(fontName, heightDots, widthDots);
    }

    public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return TryUserFont(fontName, out UserFont? userFont)
            ? userFont!.MeasureLine(heightDots, widthDots, text)
            : ZplFonts.MeasureLine(fontName, heightDots, widthDots, text);
    }

    public bool SupportsFont(char fontName)
    {
        return (fontName >= 'A' && fontName <= 'H') || (fontName >= 'P' && fontName <= 'V') || fontName == '0' || TryUserFont(fontName, out _);
    }

    public bool TryResolveFont(string reference, out char fontName)
    {
        fontName = '\0';
        if (registry == null || !registry.TryGet(reference, out UserFont? font) || font == null)
        {
            return false;
        }

        int index = resolved.IndexOf(font);
        if (index < 0)
        {
            index = resolved.Count;
            resolved.Add(font);
        }

        fontName = (char)(FirstResolvedFont + index);
        return true;
    }

    public bool TryDecodeCodePage(int codePage, ReadOnlySpan<byte> bytes, ByteRemap? remap, out string text)
    {
        return ZplCodePages.TryDecode(codePage, bytes, out text, remap);
    }

    private bool TryUserFont(char fontName, out UserFont? font)
    {
        font = null;
        if (fontName >= FirstResolvedFont)
        {
            int index = fontName - FirstResolvedFont;
            if (index < resolved.Count)
            {
                font = resolved[index];
                return true;
            }

            return false;
        }

        return registry != null && registry.TryGetLetter(fontName, out font) && font != null;
    }
}
