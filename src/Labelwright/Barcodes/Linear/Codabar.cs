#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Codabar
{
    internal const string Alphabet = "0123456789-$:/.+ABCD";

    internal static readonly string[] Patterns =
    {
        "nnnnnww", "nnnnwwn", "nnnwnnw", "wwnnnnn", "nnwnnwn", "wnnnnwn", "nwnnnnw", "nwnnwnn", "nwwnnnn", "wnnwnnn",
        "nnnwwnn", "nnwwnnn", "wnnnwnw", "wnwnnnw", "wnwnwnn", "nnwnwnw",
        "nnwwnwn", "nwnwnnw", "nnnwnww", "nnnwwwn",
    };

    public static LinearSymbol Encode(string data, bool mod16Check, char startCharacter, char stopCharacter, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        char start = NormalizeGuard(startCharacter);
        char stop = NormalizeGuard(stopCharacter);
        var body = new StringBuilder();
        foreach (char character in BarcodeLimits.ClampInput(data))
        {
            char upper = character >= 'a' && character <= 'd' ? (char)(character - 32) : character;
            int index = Alphabet.IndexOf(upper);
            if (index >= 0 && index < 16)
            {
                body.Append(upper);
            }
        }

        if (body.Length == 0)
        {
            return LinearSymbol.Empty();
        }

        if (mod16Check)
        {
            int sum = Alphabet.IndexOf(start);
            foreach (char character in body.ToString())
            {
                sum += Alphabet.IndexOf(character);
            }

            sum += Alphabet.IndexOf(stop);
            body.Append(Alphabet[(16 - sum % 16) % 16]);
        }

        string all = start.ToString() + body + stop;
        var runs = new List<int>();
        for (int i = 0; i < all.Length; i++)
        {
            if (i > 0)
            {
                runs.Add(narrow);
            }

            ModuleBits.AppendElements(runs, Patterns[Alphabet.IndexOf(all[i])], narrow, wide);
        }

        return LinearSymbol.FromRuns(runs, all);
    }

    private static char NormalizeGuard(char character)
    {
        char upper = character >= 'a' && character <= 'd' ? (char)(character - 32) : character;
        return upper >= 'A' && upper <= 'D' ? upper : 'A';
    }
}
