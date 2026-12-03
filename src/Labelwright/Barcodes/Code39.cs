#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Code39
{
    internal const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";

    internal static readonly string[] Patterns =
    {
        "nnnwwnwnn", "wnnwnnnnw", "nnwwnnnnw", "wnwwnnnnn", "nnnwwnnnw", "wnnwwnnnn", "nnwwwnnnn", "nnnwnnwnw",
        "wnnwnnwnn", "nnwwnnwnn", "wnnnnwnnw", "nnwnnwnnw", "wnwnnwnnn", "nnnnwwnnw", "wnnnwwnnn", "nnwnwwnnn",
        "nnnnnwwnw", "wnnnnwwnn", "nnwnnwwnn", "nnnnwwwnn", "wnnnnnnww", "nnwnnnnww", "wnwnnnnwn", "nnnnwnnww",
        "wnnnwnnwn", "nnwnwnnwn", "nnnnnnwww", "wnnnnnwwn", "nnwnnnwwn", "nnnnwnwwn", "wwnnnnnnw", "nwwnnnnnw",
        "wwwnnnnnn", "nwnnwnnnw", "wwnnwnnnn", "nwwnwnnnn", "nwnnnnwnw", "wwnnnnwnn", "nwwnnnwnn", "nwnwnwnnn",
        "nwnwnnnwn", "nwnnnwnwn", "nnnwnwnwn",
    };

    internal const string StartStopPattern = "nwnnwnwnn";

    public static LinearSymbol Encode(string data, bool mod43Check, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        string input = BarcodeLimits.ClampInput(data);

        var accepted = new StringBuilder();
        foreach (char character in input)
        {
            char normalized = character >= 'a' && character <= 'z' ? (char)(character - 32) : character;
            if (Alphabet.IndexOf(normalized) >= 0)
            {
                accepted.Append(normalized);
            }
        }

        if (accepted.Length == 0)
        {
            return LinearSymbol.Empty();
        }

        if (mod43Check)
        {
            int sum = 0;
            for (int i = 0; i < accepted.Length; i++)
            {
                sum += Alphabet.IndexOf(accepted[i]);
            }

            accepted.Append(Alphabet[sum % 43]);
        }

        var runs = new List<int>(accepted.Length * 10 + 20);
        AppendPattern(runs, StartStopPattern, narrow, wide);
        for (int i = 0; i < accepted.Length; i++)
        {
            runs.Add(narrow);
            AppendPattern(runs, Patterns[Alphabet.IndexOf(accepted[i])], narrow, wide);
        }

        runs.Add(narrow);
        AppendPattern(runs, StartStopPattern, narrow, wide);
        return LinearSymbol.FromRuns(runs, accepted.ToString());
    }

    private static void AppendPattern(List<int> runs, string pattern, int narrow, int wide)
    {
        foreach (char element in pattern)
        {
            runs.Add(element == 'w' ? wide : narrow);
        }
    }
}
