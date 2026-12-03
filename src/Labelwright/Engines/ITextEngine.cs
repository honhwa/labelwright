using System;
using Labelwright.Drawing;
using Labelwright.Text.Encodings;

namespace Labelwright.Engines;

internal interface ITextEngine
{
    MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text);

    int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text);

    int NominalBaseline(char fontName, int heightDots, int widthDots);

    bool SupportsFont(char fontName)
    {
        return (fontName >= 'A' && fontName <= 'H') || fontName == '0';
    }

    bool TryResolveFont(string reference, out char fontName)
    {
        fontName = '\0';
        return false;
    }

    bool TryDecodeCodePage(int codePage, ReadOnlySpan<byte> bytes, ByteRemap? remap, out string text)
    {
        text = string.Empty;
        return false;
    }
}
