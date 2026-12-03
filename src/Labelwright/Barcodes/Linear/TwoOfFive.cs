#nullable enable
using System.Collections.Generic;

namespace Labelwright.Barcodes;

internal static class TwoOfFive
{
    private const string StartPattern = "wnwnn";
    private const string StopPattern = "wnnnw";

    public static LinearSymbol Encode(string data, bool mod10Check, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(data));
        if (digits.Length == 0)
        {
            return LinearSymbol.Empty();
        }

        if (mod10Check)
        {
            digits += Code128.Mod10CheckDigit(digits);
        }

        var runs = new List<int>();
        AppendBars(runs, StartPattern, narrow, wide);
        foreach (char digit in digits)
        {
            runs.Add(narrow);
            AppendBars(runs, Interleaved2of5.DigitPatterns[digit - '0'], narrow, wide);
        }

        runs.Add(narrow);
        AppendBars(runs, StopPattern, narrow, wide);
        return LinearSymbol.FromRuns(runs, digits);
    }

    private static void AppendBars(List<int> runs, string pattern, int narrow, int wide)
    {
        for (int i = 0; i < pattern.Length; i++)
        {
            if (i > 0)
            {
                runs.Add(narrow);
            }

            runs.Add(pattern[i] == 'w' ? wide : narrow);
        }
    }
}
