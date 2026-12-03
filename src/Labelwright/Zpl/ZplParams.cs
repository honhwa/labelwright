using System;
using System.Globalization;

namespace Labelwright.Zpl;

internal sealed class ZplParams
{
    private const int MaxParts = 16;

    private readonly int[] starts = new int[MaxParts];
    private readonly int[] lengths = new int[MaxParts];
    private string text = string.Empty;

    public int Count { get; private set; }

    public char Delimiter { get; set; } = ',';

    public int ClampedCount { get; private set; }

    public void ResetClamps()
    {
        ClampedCount = 0;
    }

    public void Load(string source, int start, int length, int maxParts)
    {
        text = source;
        Count = 0;
        if (length <= 0)
        {
            return;
        }

        int limit = Math.Clamp(maxParts, 1, MaxParts);
        int end = start + length;
        int partStart = start;
        for (int i = start; i < end; i++)
        {
            if (source[i] == Delimiter && Count < limit - 1)
            {
                starts[Count] = partStart;
                lengths[Count] = i - partStart;
                Count++;
                partStart = i + 1;
            }
        }

        starts[Count] = partStart;
        lengths[Count] = end - partStart;
        Count++;
    }

    public ReadOnlySpan<char> Raw(int index)
    {
        if (index < 0 || index >= Count)
        {
            return ReadOnlySpan<char>.Empty;
        }

        return text.AsSpan(starts[index], lengths[index]);
    }

    public ReadOnlySpan<char> Trimmed(int index)
    {
        return Raw(index).Trim();
    }

    public bool Has(int index)
    {
        return Trimmed(index).Length > 0;
    }

    public int Int(int index, int fallback, int min, int max)
    {
        ReadOnlySpan<char> part = Trimmed(index);
        if (!TryParseInteger(part, out long value))
        {
            return fallback;
        }

        long bounded = Math.Clamp(value, min, max);
        if (bounded != value)
        {
            ClampedCount++;
        }

        return (int)bounded;
    }

    public double Double(int index, double fallback, double min, double max)
    {
        ReadOnlySpan<char> part = Trimmed(index);
        if (part.Length == 0 || part.Length > 24)
        {
            return fallback;
        }

        if (!double.TryParse(part, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        {
            return fallback;
        }

        double boundedValue = Math.Clamp(value, min, max);
        if (boundedValue != value)
        {
            ClampedCount++;
        }

        return boundedValue;
    }

    public char Letter(int index, char fallback)
    {
        ReadOnlySpan<char> part = Trimmed(index);
        if (part.Length == 0)
        {
            return fallback;
        }

        char c = part[0];
        return c >= 'a' && c <= 'z' ? (char)(c - 32) : c;
    }

    public bool YesNo(int index, bool fallback)
    {
        char c = Letter(index, '\0');
        if (c == 'Y')
        {
            return true;
        }

        return c == 'N' ? false : fallback;
    }

    private static bool TryParseInteger(ReadOnlySpan<char> part, out long value)
    {
        value = 0;
        int i = 0;
        bool negative = false;
        if (i < part.Length && (part[i] == '-' || part[i] == '+'))
        {
            negative = part[i] == '-';
            i++;
        }

        int digits = 0;
        long accumulator = 0;
        while (i < part.Length && part[i] >= '0' && part[i] <= '9')
        {
            if (accumulator < 1_000_000_000_000L)
            {
                accumulator = (accumulator * 10) + (part[i] - '0');
            }

            digits++;
            i++;
        }

        if (digits == 0)
        {
            return false;
        }

        value = negative ? -accumulator : accumulator;
        return true;
    }
}
