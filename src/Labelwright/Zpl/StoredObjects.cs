using System;
using System.Collections.Generic;
using Labelwright.Drawing;

namespace Labelwright.Zpl;

internal sealed class StoredObjects
{
    public const string GraphicExtension = ".GRF";
    public const string FormatExtension = ".ZPL";

    private const int MaxNameLength = 64;

    private readonly Dictionary<string, string> formats = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, MonoMask> graphics = new Dictionary<string, MonoMask>(StringComparer.Ordinal);
    private readonly int maxFormats;
    private readonly int maxFormatBytes;
    private readonly int maxGraphics;
    private readonly int maxGraphicBytes;
    private long formatBytes;
    private long graphicBytes;

    public StoredObjects(RenderOptions options)
    {
        maxFormats = options.MaxStoredFormats;
        maxFormatBytes = options.MaxStoredFormatBytes;
        maxGraphics = options.MaxStoredGraphics;
        maxGraphicBytes = options.MaxStoredGraphicBytes;
    }

    public int FormatCount => formats.Count;

    public int GraphicCount => graphics.Count;

    private static string StripControlCharacters(string text)
    {
        int index = 0;
        while (index < text.Length && !char.IsControl(text[index]))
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
            if (!char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    public static string NormalizeName(string reference, string defaultExtension)
    {
        string name = StripControlCharacters(reference).Trim();
        int colon = name.IndexOf(':');
        if (colon >= 0 && colon <= 1)
        {
            name = name.Substring(colon + 1);
        }

        if (name.Length > MaxNameLength)
        {
            name = name.Substring(0, MaxNameLength);
        }

        name = name.ToUpperInvariant();
        if (name.Length > 0 && name.IndexOf('.') < 0)
        {
            name += defaultExtension;
        }

        return name;
    }

    public bool TryStoreFormat(string name, string text, out string failure)
    {
        failure = string.Empty;
        if (name.Length == 0)
        {
            failure = "the stored object has no name";
            return false;
        }

        long existing = formats.TryGetValue(name, out string? previous) ? previous.Length : 0;
        if (previous == null && formats.Count >= maxFormats)
        {
            failure = "the stored format limit was reached";
            return false;
        }

        if (formatBytes - existing + text.Length > maxFormatBytes)
        {
            failure = "the stored format size limit was reached";
            return false;
        }

        formatBytes = formatBytes - existing + text.Length;
        formats[name] = text;
        return true;
    }

    public bool TryGetFormat(string name, out string text)
    {
        if (formats.TryGetValue(name, out string? value))
        {
            text = value;
            return true;
        }

        text = string.Empty;
        return false;
    }

    public bool TryStoreGraphic(string name, MonoMask mask, out string failure)
    {
        failure = string.Empty;
        if (name.Length == 0)
        {
            failure = "the stored object has no name";
            return false;
        }

        long existing = graphics.TryGetValue(name, out MonoMask? previous) ? previous.Bits.Length : 0;
        if (previous == null && graphics.Count >= maxGraphics)
        {
            failure = "the stored graphic limit was reached";
            return false;
        }

        if (graphicBytes - existing + mask.Bits.Length > maxGraphicBytes)
        {
            failure = "the stored graphic size limit was reached";
            return false;
        }

        graphicBytes = graphicBytes - existing + mask.Bits.Length;
        graphics[name] = mask;
        return true;
    }

    public bool TryGetGraphic(string name, out MonoMask mask)
    {
        if (graphics.TryGetValue(name, out MonoMask? value))
        {
            mask = value;
            return true;
        }

        mask = null!;
        return false;
    }

    public int DeleteGraphics(string pattern)
    {
        var doomed = new List<string>();
        foreach (string name in graphics.Keys)
        {
            if (Matches(pattern, name))
            {
                doomed.Add(name);
            }
        }

        foreach (string name in doomed)
        {
            graphicBytes -= graphics[name].Bits.Length;
            graphics.Remove(name);
        }

        return doomed.Count;
    }

    public void ClearGraphics()
    {
        graphics.Clear();
        graphicBytes = 0;
    }

    private static bool Matches(string pattern, string name)
    {
        int p = 0;
        int n = 0;
        int starPattern = -1;
        int starName = 0;
        while (n < name.Length)
        {
            if (p < pattern.Length && (pattern[p] == '?' || pattern[p] == name[n]))
            {
                p++;
                n++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                starPattern = p++;
                starName = n;
            }
            else if (starPattern >= 0)
            {
                p = starPattern + 1;
                n = ++starName;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }
}
