#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal sealed class TextGroup
{
    public string Text = string.Empty;
    public int X;
    public int Width;
}

internal sealed class GuardedLinearSymbol
{
    public LinearSymbol Symbol = LinearSymbol.Empty();
    public bool[] ExtendedRuns = Array.Empty<bool>();
    public TextGroup[] TextGroups = Array.Empty<TextGroup>();
    public bool TextAbove;

    public static GuardedLinearSymbol Empty()
    {
        return new GuardedLinearSymbol();
    }
}

internal sealed class HeightBarSymbol
{
    public bool[] TallBars = Array.Empty<bool>();
    public int BarWidth;
    public int Pitch;
    public int TotalWidth;
    public string Text = string.Empty;

    public static HeightBarSymbol Empty()
    {
        return new HeightBarSymbol();
    }
}

internal static class ModuleBits
{
    public static LinearSymbol ToSymbol(string bits, int moduleWidth, string text)
    {
        return ToSymbol(bits, moduleWidth, text, null, out _);
    }

    public static LinearSymbol ToSymbol(string bits, int moduleWidth, string text, bool[]? extendedModules, out bool[] extendedRuns)
    {
        var runs = new List<int>();
        var extended = new List<bool>();
        int index = 0;
        while (index < bits.Length)
        {
            char value = bits[index];
            int start = index;
            bool anyExtended = false;
            while (index < bits.Length && bits[index] == value)
            {
                if (extendedModules != null && index < extendedModules.Length && extendedModules[index])
                {
                    anyExtended = true;
                }

                index++;
            }

            runs.Add((index - start) * moduleWidth);
            extended.Add(anyExtended);
        }

        extendedRuns = extended.ToArray();
        return LinearSymbol.FromRuns(runs, text);
    }

    public static string DigitsOnly(string input)
    {
        var digits = new StringBuilder();
        foreach (char character in input)
        {
            if (character >= '0' && character <= '9')
            {
                digits.Append(character);
            }
        }

        return digits.ToString();
    }

    public static bool[] Range(int length, params (int First, int Last)[] ranges)
    {
        var flags = new bool[length];
        foreach ((int first, int last) in ranges)
        {
            for (int i = first; i <= last && i < length; i++)
            {
                if (i >= 0)
                {
                    flags[i] = true;
                }
            }
        }

        return flags;
    }

    public static void AppendElements(List<int> runs, string pattern, int narrow, int wide)
    {
        foreach (char element in pattern)
        {
            runs.Add(element == 'w' ? wide : narrow);
        }
    }
}
