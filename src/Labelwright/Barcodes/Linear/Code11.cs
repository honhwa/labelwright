#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Code11
{
    internal const string Alphabet = "0123456789-";

    internal static readonly string[] Patterns =
    {
        "nnnnw", "wnnnw", "nwnnw", "wwnnn", "nnwnw", "wnwnn", "nwwnn", "nnnww", "wnnwn", "wnnnn", "nnwnn",
    };

    internal const string StartStopPattern = "nnwwn";

    public static LinearSymbol Encode(string data, int checkDigits, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        var values = new List<int>();
        foreach (char character in BarcodeLimits.ClampInput(data))
        {
            int index = Alphabet.IndexOf(character);
            if (index >= 0)
            {
                values.Add(index);
            }
        }

        if (values.Count == 0)
        {
            return LinearSymbol.Empty();
        }

        int digitsWanted = checkDigits <= 0 ? 0 : checkDigits >= 2 ? 2 : 1;
        if (digitsWanted >= 1)
        {
            values.Add(Check(values, 10));
        }

        if (digitsWanted == 2)
        {
            values.Add(Check(values, 9));
        }

        var runs = new List<int>();
        var text = new StringBuilder();
        ModuleBits.AppendElements(runs, StartStopPattern, narrow, wide);
        foreach (int value in values)
        {
            runs.Add(narrow);
            ModuleBits.AppendElements(runs, Patterns[value], narrow, wide);
            text.Append(Alphabet[value]);
        }

        runs.Add(narrow);
        ModuleBits.AppendElements(runs, StartStopPattern, narrow, wide);
        return LinearSymbol.FromRuns(runs, text.ToString());
    }

    private static int Check(List<int> values, int maximumWeight)
    {
        int sum = 0;
        int weight = 1;
        for (int i = values.Count - 1; i >= 0; i--)
        {
            sum += values[i] * weight;
            weight = weight == maximumWeight ? 1 : weight + 1;
        }

        return sum % 11;
    }
}
