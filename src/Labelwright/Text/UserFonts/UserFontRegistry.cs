using System;
using System.Collections.Generic;

namespace Labelwright.Text.UserFonts;

internal sealed class UserFontRegistry
{
    private const int MaxNameLength = 64;

    private readonly object gate = new();
    private readonly Dictionary<string, UserFont> byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UserFont> byFileName = new(StringComparer.Ordinal);
    private readonly Dictionary<char, UserFont> byLetter = new();
    private readonly UserFontLimits limits;

    public UserFontRegistry()
        : this(new UserFontLimits())
    {
    }

    public UserFontRegistry(UserFontLimits limits)
    {
        this.limits = limits;
    }

    public int Count
    {
        get
        {
            lock (gate)
            {
                return byName.Count + byLetter.Count;
            }
        }
    }

    public FontRegistrationResult Register(string name, ReadOnlySpan<byte> data)
    {
        var parsed = Parse(name, data, out var normalized, out var font);
        if (parsed != FontRegistrationStatus.Registered)
        {
            return new FontRegistrationResult(parsed);
        }

        lock (gate)
        {
            if (!byName.ContainsKey(normalized!) && byName.Count + byLetter.Count >= limits.MaxFonts)
            {
                return new FontRegistrationResult(FontRegistrationStatus.TooManyFonts);
            }

            var userFont = new UserFont(normalized!, font!);
            byName[normalized!] = userFont;
            byFileName[FileNameOf(normalized!)] = userFont;
        }

        return new FontRegistrationResult(FontRegistrationStatus.Registered);
    }

    public FontRegistrationResult RegisterLetter(char letter, ReadOnlySpan<byte> data)
    {
        if (!IsFontLetter(letter))
        {
            return new FontRegistrationResult(FontRegistrationStatus.InvalidName);
        }

        var key = char.ToUpperInvariant(letter);
        var parsed = Parse(key.ToString(), data, out _, out var font);
        if (parsed != FontRegistrationStatus.Registered)
        {
            return new FontRegistrationResult(parsed);
        }

        lock (gate)
        {
            if (!byLetter.ContainsKey(key) && byName.Count + byLetter.Count >= limits.MaxFonts)
            {
                return new FontRegistrationResult(FontRegistrationStatus.TooManyFonts);
            }

            byLetter[key] = new UserFont(key.ToString(), font!);
        }

        return new FontRegistrationResult(FontRegistrationStatus.Registered);
    }

    public bool AssignLetter(char letter, string name)
    {
        if (!IsFontLetter(letter) || !TryGet(name, out var font) || font == null)
        {
            return false;
        }

        var key = char.ToUpperInvariant(letter);
        lock (gate)
        {
            if (!byLetter.ContainsKey(key) && byName.Count + byLetter.Count >= limits.MaxFonts)
            {
                return false;
            }

            byLetter[key] = font;
        }

        return true;
    }

    public bool TryGet(string name, out UserFont? font)
    {
        font = null;
        var normalized = Normalize(name);
        if (normalized == null)
        {
            return false;
        }

        lock (gate)
        {
            return byName.TryGetValue(normalized, out font) || byFileName.TryGetValue(FileNameOf(normalized), out font);
        }
    }

    public bool TryGetLetter(char letter, out UserFont? font)
    {
        lock (gate)
        {
            return byLetter.TryGetValue(char.ToUpperInvariant(letter), out font);
        }
    }

    public bool Remove(string name)
    {
        var normalized = Normalize(name);
        if (normalized == null)
        {
            return false;
        }

        lock (gate)
        {
            if (!byName.Remove(normalized, out var removed))
            {
                return false;
            }

            var fileName = FileNameOf(normalized);
            if (byFileName.TryGetValue(fileName, out var current) && ReferenceEquals(current, removed))
            {
                byFileName.Remove(fileName);
            }

            return true;
        }
    }

    private FontRegistrationStatus Parse(string name, ReadOnlySpan<byte> data, out string? normalized, out TrueTypeFont? font)
    {
        font = null;
        normalized = Normalize(name);
        if (normalized == null)
        {
            return FontRegistrationStatus.InvalidName;
        }

        if (data.Length < 12)
        {
            return FontRegistrationStatus.Empty;
        }

        if (data.Length > limits.MaxFontBytes)
        {
            return FontRegistrationStatus.TooLarge;
        }

        var signature = (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
        if (signature == 0x74746366)
        {
            return FontRegistrationStatus.UnsupportedCollection;
        }

        if (signature == 0x4F54544F)
        {
            return FontRegistrationStatus.UnsupportedOutlines;
        }

        if (!TrueTypeFont.TryParse(data.ToArray(), out font) || font == null)
        {
            return FontRegistrationStatus.Malformed;
        }

        if (font.GlyphCount > limits.MaxGlyphs)
        {
            return FontRegistrationStatus.TooManyGlyphs;
        }

        if (font.CapHeightUnits < font.UnitsPerEm * 0.1f || font.CapHeightUnits > font.UnitsPerEm * 2f)
        {
            return FontRegistrationStatus.InvalidMetrics;
        }

        return FontRegistrationStatus.Registered;
    }

    private static string? Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var trimmed = name.Trim();
        if (trimmed.Length > MaxNameLength)
        {
            return null;
        }

        foreach (var character in trimmed)
        {
            if (character < 0x20 || character > 0x7E)
            {
                return null;
            }
        }

        return trimmed.ToUpperInvariant();
    }

    private static string FileNameOf(string normalized)
    {
        return normalized.Length > 2 && normalized[1] == ':' ? normalized.Substring(2) : normalized;
    }

    private static bool IsFontLetter(char letter)
    {
        return (letter >= 'A' && letter <= 'Z') || (letter >= 'a' && letter <= 'z') || (letter >= '0' && letter <= '9');
    }
}
