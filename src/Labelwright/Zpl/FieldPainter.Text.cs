using System;
using System.Collections.Generic;
using System.Text;
using Labelwright.Drawing;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal sealed partial class FieldPainter
{
    private const char SoftHyphen = '­';
    private const long MeasureBaseCost = 200;
    private const long MeasureCostPerChar = 3_500;
    private const long RenderBaseCost = 2_000;
    private const long RenderCostPerChar = 1_000;

    private int Measure(char font, int height, int width, string text)
    {
        budget.Spend(MeasureBaseCost + (text.Length * MeasureCostPerChar));
        return Math.Max(0, textEngine.MeasureLine(font, height, width, text));
    }

    private MonoMask? Render(char font, int height, int width, string text)
    {
        budget.Spend(RenderBaseCost + (text.Length * RenderCostPerChar));
        long expectedWidth = textEngine.MeasureLine(font, height, width, text);
        if (expectedWidth <= 0 || expectedWidth * height > options.MaxTotalPixels)
        {
            return null;
        }

        MonoMask? mask = textEngine.RenderLine(font, height, width, text);
        if (mask == null || !mask.IsUsable || (long)mask.Width * mask.Height > options.MaxTotalPixels)
        {
            return null;
        }

        budget.Spend(((long)mask.Width * mask.Height / 8) + 1);
        return mask;
    }

    private static string ConvertBlockEscapes(string text)
    {
        if (text.IndexOf('\\') < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length)
            {
                char next = text[i + 1];
                if (next == '&')
                {
                    builder.Append('\n');
                    i++;
                    continue;
                }

                if (next == '\\')
                {
                    builder.Append('\\');
                    i++;
                    continue;
                }

                if (next == '(' && i + 3 < text.Length && text[i + 2] == '*' && text[i + 3] == ')')
                {
                    builder.Append(SoftHyphen);
                    i += 3;
                    continue;
                }
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private static void ShiftAlongText(Rotation rotation, long distance, ref long originX, ref long originY)
    {
        switch (rotation)
        {
            case Rotation.Clockwise90:
                originY -= distance;
                break;
            case Rotation.Rotate180:
                originX += distance;
                break;
            case Rotation.Clockwise270:
                originY += distance;
                break;
            default:
                originX -= distance;
                break;
        }
    }

    private static string StripControlCharacters(string text)
    {
        int index = 0;
        while (index < text.Length && text[index] >= 0x20)
        {
            index++;
        }

        if (index == text.Length)
        {
            return text;
        }

        var builder = new System.Text.StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c >= 0x20)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private void PaintText(FieldState field, string text, long x, long y, DrawMode mode)
    {
        text = StripControlCharacters(text);
        char font = field.FontName != '\0' ? field.FontName : settings.DefaultFont;
        int height = settings.DefaultFontHeight;
        int width = settings.DefaultFontWidth;
        if (field.FontName != '\0')
        {
            height = field.FontHeight > 0 ? field.FontHeight : settings.DefaultFontHeight;
            width = field.FontHeight > 0 ? field.FontWidth : settings.DefaultFontWidth;
        }

        height = Math.Clamp(height, 1, MaxFontDots);
        width = Math.Clamp(width, 0, MaxFontDots);
        char orientation = field.FontOrientation != '\0' ? field.FontOrientation : settings.FieldOrientation;
        Rotation rotation = RotationParser.FromOrientation(orientation);
        int justification = field.Justification >= 0 ? field.Justification : settings.DefaultJustification;

        BlockSpec? block = field.Block != null && field.Block.Width > 0 ? field.Block : null;
        if (block != null)
        {
            text = ConvertBlockEscapes(text);
        }
        else if (field.Direction != 'H' || field.DirectionGap > 0)
        {
            PaintSpacedText(field, text, font, height, width, rotation, justification, x, y, mode);
            return;
        }

        List<WrappedLine> lines = block != null
            ? Wrap(text, block, font, height, width)
            : new List<WrappedLine> { new WrappedLine(new[] { text }, true, 0) };

        int pitch = Math.Max(1, height + (block?.LineSpacing ?? 0));
        int referenceBaseline = Math.Clamp(textEngine.NominalBaseline(font, height, width), 0, MaxFontDots * 2);
        long blockWidth = block != null ? block.Width : Measure(font, height, width, text);
        long blockHeight = (((long)lines.Count - 1) * pitch) + height;
        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        if (justification == 1)
        {
            ShiftAlongText(rotation, blockWidth, ref originX, ref originY);
        }

        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? referenceBaseline : 0, rotation);

        for (int index = 0; index < lines.Count; index++)
        {
            WrappedLine line = lines[index];
            if (line.Words.Length == 0)
            {
                continue;
            }

            int indent = line.IndexInParagraph > 0 && block != null ? block.HangingIndent : 0;
            int available = block != null ? Math.Max(1, block.Width - indent) : 0;
            bool justify = block != null && block.Justify == 'J' && !line.EndsParagraph && line.Words.Length > 1;

            if (justify)
            {
                PaintJustifiedLine(line, font, height, width, available, indent, (long)index * pitch, space, referenceBaseline, mode);
                continue;
            }

            string lineText = string.Join(" ", line.Words);
            MonoMask? mask = Render(font, height, width, lineText);
            if (mask == null)
            {
                continue;
            }

            long offsetU = indent;
            if (block != null)
            {
                offsetU += block.Justify switch
                {
                    'C' => (available - mask.Width) / 2,
                    'R' => available - mask.Width,
                    _ => 0,
                };
            }

            long offsetV = ((long)index * pitch) + referenceBaseline - mask.Baseline;
            space.Blit(mask, offsetU, offsetV, mode);
        }
    }

    private void PaintSpacedText(FieldState field, string text, char font, int height, int width, Rotation rotation, int justification, long x, long y, DrawMode mode)
    {
        var elements = new List<string>();
        for (int i = 0; i < text.Length; i++)
        {
            int length = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
            elements.Add(text.Substring(i, length));
            i += length - 1;
        }

        if (field.Direction == 'R')
        {
            elements.Reverse();
        }

        bool vertical = field.Direction == 'V';
        int gap = Math.Clamp(field.DirectionGap, 0, 9999);
        var advances = new int[elements.Count];
        long total = 0;
        long widest = 0;
        for (int i = 0; i < elements.Count; i++)
        {
            advances[i] = Measure(font, height, width, elements[i]);
            widest = Math.Max(widest, advances[i]);
            total += vertical ? height : advances[i];
            total += i + 1 < elements.Count ? gap : 0;
        }

        int referenceBaseline = Math.Clamp(textEngine.NominalBaseline(font, height, width), 0, MaxFontDots * 2);
        long blockWidth = vertical ? widest : total;
        long blockHeight = vertical ? total : height;
        ResolveOrigin(field, rotation, x, y, blockWidth, blockHeight, out long originX, out long originY);
        if (justification == 1 && !vertical)
        {
            ShiftAlongText(rotation, blockWidth, ref originX, ref originY);
        }

        var space = new LocalSpace(canvas, originX, originY, 0, field.UseTypeset ? referenceBaseline : 0, rotation);
        long cursor = 0;
        for (int i = 0; i < elements.Count; i++)
        {
            MonoMask? mask = Render(font, height, width, elements[i]);
            if (mask != null)
            {
                if (vertical)
                {
                    space.Blit(mask, 0, cursor + referenceBaseline - mask.Baseline, mode);
                }
                else
                {
                    space.Blit(mask, cursor, referenceBaseline - mask.Baseline, mode);
                }
            }

            cursor += (vertical ? height : advances[i]) + gap;
        }
    }

    private void PaintJustifiedLine(WrappedLine line, char font, int height, int width, int available, int indent, long lineTop, LocalSpace space, int referenceBaseline, DrawMode mode)
    {
        var masks = new List<MonoMask>(line.Words.Length);
        long wordsWidth = 0;
        foreach (string word in line.Words)
        {
            MonoMask? mask = Render(font, height, width, word);
            if (mask == null)
            {
                return;
            }

            masks.Add(mask);
            wordsWidth += mask.Width;
        }

        long gaps = masks.Count - 1;
        long freeSpace = Math.Max(0, available - wordsWidth);
        long cursor = indent;
        for (int i = 0; i < masks.Count; i++)
        {
            MonoMask mask = masks[i];
            space.Blit(mask, cursor, lineTop + referenceBaseline - mask.Baseline, mode);
            long gapBefore = (freeSpace * (i + 1) / gaps) - (freeSpace * i / gaps);
            cursor += mask.Width + gapBefore;
        }
    }

    private List<WrappedLine> Wrap(string text, BlockSpec block, char font, int height, int width)
    {
        var lines = new List<WrappedLine>();
        int maxLines = Math.Clamp(block.MaxLines, 1, 1000);
        int start = 0;
        while (lines.Count < maxLines)
        {
            int separator = text.IndexOf('\n', start);
            int end = separator < 0 ? text.Length : separator;
            WrapParagraph(text.Substring(start, end - start), block, font, height, width, maxLines, lines);
            if (separator < 0)
            {
                break;
            }

            start = separator + 1;
        }

        return lines;
    }

    private static string StripSoftHyphens(string word)
    {
        return word.IndexOf(SoftHyphen) < 0 ? word : word.Replace(SoftHyphen.ToString(), string.Empty);
    }

    private bool TrySplitAtSoftHyphen(string word, string currentText, int available, char font, int height, int width, out string head, out string rest)
    {
        string[] segments = word.Split(SoftHyphen);
        for (int k = segments.Length - 1; k >= 1; k--)
        {
            string prefix = string.Join(string.Empty, segments, 0, k);
            if (prefix.Length == 0)
            {
                continue;
            }

            string candidate = currentText.Length == 0 ? prefix + "-" : currentText + " " + prefix + "-";
            if (Measure(font, height, width, candidate) <= available)
            {
                head = prefix + "-";
                rest = string.Join(SoftHyphen.ToString(), segments, k, segments.Length - k);
                return true;
            }
        }

        head = string.Empty;
        rest = string.Empty;
        return false;
    }

    private void WrapParagraph(string paragraph, BlockSpec block, char font, int height, int width, int maxLines, List<WrappedLine> lines)
    {
        string[] words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = new List<string>();
        string currentText = string.Empty;
        int indexInParagraph = 0;
        int firstLineOfParagraph = lines.Count;

        void Emit()
        {
            lines.Add(new WrappedLine(current.ToArray(), false, indexInParagraph));
            indexInParagraph++;
            current.Clear();
            currentText = string.Empty;
        }

        foreach (string word in words)
        {
            string remaining = word;
            while (remaining.Length > 0)
            {
                if (lines.Count >= maxLines)
                {
                    return;
                }

                int indent = indexInParagraph > 0 ? block.HangingIndent : 0;
                int available = Math.Max(1, block.Width - indent);
                string clean = StripSoftHyphens(remaining);
                if (clean.Length == 0)
                {
                    break;
                }

                string candidate = currentText.Length == 0 ? clean : currentText + " " + clean;
                if (Measure(font, height, width, candidate) <= available)
                {
                    current.Add(clean);
                    currentText = candidate;
                    remaining = string.Empty;
                }
                else if (remaining.IndexOf(SoftHyphen) >= 0 && TrySplitAtSoftHyphen(remaining, currentText, available, font, height, width, out string head, out string rest))
                {
                    current.Add(head);
                    Emit();
                    remaining = rest;
                }
                else if (current.Count > 0)
                {
                    Emit();
                }
                else
                {
                    int fit = LargestFittingPrefix(clean, available, font, height, width);
                    current.Add(clean.Substring(0, fit));
                    currentText = current[0];
                    remaining = clean.Substring(fit);
                    Emit();
                }
            }
        }

        if (lines.Count >= maxLines)
        {
            return;
        }

        if (current.Count > 0 || lines.Count == firstLineOfParagraph)
        {
            Emit();
        }

        lines[lines.Count - 1].EndsParagraph = true;
    }

    private int LargestFittingPrefix(string word, int available, char font, int height, int width)
    {
        int low = 1;
        int high = word.Length;
        while (low < high)
        {
            int middle = low + ((high - low + 1) / 2);
            if (Measure(font, height, width, word.Substring(0, middle)) <= available)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    private sealed class WrappedLine
    {
        public WrappedLine(string[] words, bool endsParagraph, int indexInParagraph)
        {
            Words = words;
            EndsParagraph = endsParagraph;
            IndexInParagraph = indexInParagraph;
        }

        public string[] Words { get; }

        public bool EndsParagraph { get; set; }

        public int IndexInParagraph { get; }
    }
}
