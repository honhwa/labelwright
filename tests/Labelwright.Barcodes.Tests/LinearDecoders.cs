using System.Text;
using Labelwright.Barcodes;

namespace Labelwright.Barcodes.Tests;

internal static class LinearDecoders
{
    public static string RunsToBits(int[] runs, int moduleWidth)
    {
        var bits = new StringBuilder();
        for (int i = 0; i < runs.Length; i++)
        {
            bits.Append(i % 2 == 0 ? '1' : '0', runs[i] / moduleWidth);
        }

        return bits.ToString();
    }

    public static int[] Code128Values(int[] runs, int moduleWidth)
    {
        var values = new List<int>();
        int[] units = runs.Select(run => run / moduleWidth).ToArray();
        int position = 0;
        while (position < units.Length)
        {
            int remaining = units.Length - position;
            if (remaining == 7)
            {
                if (!MatchesPattern(units, position, Code128.PatternStrings[106]))
                {
                    return Array.Empty<int>();
                }

                values.Add(106);
                return values.ToArray();
            }

            int found = -1;
            for (int value = 0; value < 106; value++)
            {
                if (MatchesPattern(units, position, Code128.PatternStrings[value]))
                {
                    found = value;
                    break;
                }
            }

            if (found < 0)
            {
                return Array.Empty<int>();
            }

            values.Add(found);
            position += 6;
        }

        return Array.Empty<int>();
    }

    private static bool MatchesPattern(int[] units, int position, string pattern)
    {
        if (position + pattern.Length > units.Length)
        {
            return false;
        }

        for (int i = 0; i < pattern.Length; i++)
        {
            if (units[position + i] != pattern[i] - '0')
            {
                return false;
            }
        }

        return true;
    }

    public static string? DecodeCode128(int[] runs, int moduleWidth)
    {
        int[] values = Code128Values(runs, moduleWidth);
        if (values.Length < 4 || values[^1] != 106)
        {
            return null;
        }

        int checkValue = values[^2];
        long sum = values[0];
        for (int i = 1; i < values.Length - 2; i++)
        {
            sum += (long)i * values[i];
        }

        if (sum % 103 != checkValue)
        {
            return null;
        }

        int subset = values[0] - 103;
        if (subset < 0 || subset > 2)
        {
            return null;
        }

        var text = new StringBuilder();
        bool shift = false;
        for (int i = 1; i < values.Length - 2; i++)
        {
            int value = values[i];
            int effective = subset;
            if (shift && subset != 2)
            {
                effective = subset == 0 ? 1 : 0;
                shift = false;
            }

            if (effective == 2)
            {
                if (value < 100)
                {
                    text.Append(value.ToString("D2"));
                }
                else if (value == 100)
                {
                    subset = 1;
                }
                else if (value == 101)
                {
                    subset = 0;
                }

                continue;
            }

            if (value < 96)
            {
                text.Append(effective == 0 ? (char)(value < 64 ? value + 32 : value - 64) : (char)(value + 32));
            }
            else if (value == 98)
            {
                shift = true;
            }
            else if (value == 99)
            {
                subset = 2;
            }
            else if (value == 100 && effective == 0)
            {
                subset = 1;
            }
            else if (value == 101 && effective == 1)
            {
                subset = 0;
            }
        }

        return text.ToString();
    }

    public static string? DecodeCode39(int[] runs, int narrow, int wide)
    {
        var characters = new StringBuilder();
        int position = 0;
        bool first = true;
        while (position + 9 <= runs.Length)
        {
            var pattern = new StringBuilder();
            for (int i = 0; i < 9; i++)
            {
                int width = runs[position + i];
                if (width == narrow)
                {
                    pattern.Append('n');
                }
                else if (width == wide)
                {
                    pattern.Append('w');
                }
                else
                {
                    return null;
                }
            }

            position += 9;
            string text = pattern.ToString();
            bool isStartStop = text == Code39.StartStopPattern;
            int index = Array.IndexOf(Code39.Patterns, text);
            if (first)
            {
                if (!isStartStop)
                {
                    return null;
                }

                first = false;
            }
            else if (isStartStop)
            {
                return position == runs.Length ? characters.ToString() : null;
            }
            else if (index >= 0)
            {
                characters.Append(Code39.Alphabet[index]);
            }
            else
            {
                return null;
            }

            if (position < runs.Length)
            {
                if (runs[position] != narrow)
                {
                    return null;
                }

                position++;
            }
        }

        return null;
    }

    public static string? DecodeInterleaved(int[] runs, int narrow, int wide)
    {
        if (runs.Length < 4 + 10 + 3 || (runs.Length - 7) % 10 != 0)
        {
            return null;
        }

        for (int i = 0; i < 4; i++)
        {
            if (runs[i] != narrow)
            {
                return null;
            }
        }

        int stop = runs.Length - 3;
        if (runs[stop] != wide || runs[stop + 1] != narrow || runs[stop + 2] != narrow)
        {
            return null;
        }

        var digits = new StringBuilder();
        for (int position = 4; position < stop; position += 10)
        {
            var bars = new StringBuilder();
            var spaces = new StringBuilder();
            for (int element = 0; element < 5; element++)
            {
                bars.Append(runs[position + element * 2] == wide ? 'w' : 'n');
                spaces.Append(runs[position + element * 2 + 1] == wide ? 'w' : 'n');
            }

            int barDigit = Array.IndexOf(Interleaved2of5.DigitPatterns, bars.ToString());
            int spaceDigit = Array.IndexOf(Interleaved2of5.DigitPatterns, spaces.ToString());
            if (barDigit < 0 || spaceDigit < 0)
            {
                return null;
            }

            digits.Append((char)('0' + barDigit)).Append((char)('0' + spaceDigit));
        }

        return digits.ToString();
    }
}
