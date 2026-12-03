#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Interleaved2of5
{
    internal static readonly string[] DigitPatterns =
    {
        "nnwwn", "wnnnw", "nwnnw", "wwnnn", "nnwnw", "wnwnn", "nwwnn", "nnnww", "wnnwn", "nwnwn",
    };

    public static LinearSymbol Encode(string data, bool mod10Check, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        string input = BarcodeLimits.ClampInput(data);

        var digits = new StringBuilder();
        foreach (char character in input)
        {
            if (character >= '0' && character <= '9')
            {
                digits.Append(character);
            }
        }

        if (digits.Length == 0)
        {
            return LinearSymbol.Empty();
        }

        if (mod10Check)
        {
            if (digits.Length % 2 == 0)
            {
                digits.Insert(0, '0');
            }

            digits.Append(Code128.Mod10CheckDigit(digits.ToString()));
        }
        else if (digits.Length % 2 == 1)
        {
            digits.Insert(0, '0');
        }

        var runs = new List<int>(digits.Length * 5 + 10);
        for (int i = 0; i < 4; i++)
        {
            runs.Add(narrow);
        }

        for (int i = 0; i < digits.Length; i += 2)
        {
            string bars = DigitPatterns[digits[i] - '0'];
            string spaces = DigitPatterns[digits[i + 1] - '0'];
            for (int element = 0; element < 5; element++)
            {
                runs.Add(bars[element] == 'w' ? wide : narrow);
                runs.Add(spaces[element] == 'w' ? wide : narrow);
            }
        }

        runs.Add(wide);
        runs.Add(narrow);
        runs.Add(narrow);
        return LinearSymbol.FromRuns(runs, digits.ToString());
    }
}
