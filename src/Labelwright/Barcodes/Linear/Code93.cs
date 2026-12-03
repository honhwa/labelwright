#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Code93
{
    internal const string Symbols = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";

    internal static readonly string[] Patterns =
    {
        "100010100", "101001000", "101000100", "101000010", "100101000", "100100100", "100100010", "101010000",
        "100010010", "100001010", "110101000", "110100100", "110100010", "110010100", "110010010", "110001010",
        "101101000", "101100100", "101100010", "100110100", "100011010", "101011000", "101001100", "101000110",
        "100101100", "100010110", "110110100", "110110010", "110101100", "110100110", "110010110", "110011010",
        "101101100", "101100110", "100110110", "100111010", "100101110", "111010100", "111010010", "111001010",
        "101101110", "101110110", "110101110", "100100110", "111011010", "111010110", "100110010",
    };

    internal const string StartStopPattern = "101011110";

    private const int ShiftDollar = 43;
    private const int ShiftPercent = 44;
    private const int ShiftSlash = 45;
    private const int ShiftPlus = 46;

    public static LinearSymbol Encode(string data, int moduleWidth, bool printCheckCharacters)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string input = BarcodeLimits.ClampInput(data);
        var values = new List<int>();
        var text = new StringBuilder();
        foreach (char character in input)
        {
            if (character > 127)
            {
                continue;
            }

            AppendValues(values, character);
            text.Append(character);
        }

        if (values.Count == 0)
        {
            return LinearSymbol.Empty();
        }

        int checkC = Check(values, 20);
        values.Add(checkC);
        int checkK = Check(values, 15);
        values.Add(checkK);

        var bits = new StringBuilder(StartStopPattern);
        foreach (int value in values)
        {
            bits.Append(Patterns[value]);
        }

        bits.Append(StartStopPattern).Append('1');
        string visible = text.ToString();
        if (printCheckCharacters)
        {
            visible += SymbolText(checkC) + SymbolText(checkK);
        }

        return ModuleBits.ToSymbol(bits.ToString(), width, visible);
    }

    private static string SymbolText(int value)
    {
        return value < Symbols.Length ? Symbols[value].ToString() : "?";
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

        return sum % 47;
    }

    private static void AppendValues(List<int> values, char character)
    {
        int direct = Symbols.IndexOf(character);
        if (direct >= 0 && character != '$' && character != '/' && character != '+' && character != '%')
        {
            values.Add(direct);
            return;
        }

        if (direct >= 0)
        {
            values.Add(direct);
            return;
        }

        if (character == 0)
        {
            AddPair(values, ShiftPercent, 'U');
        }
        else if (character <= 26)
        {
            AddPair(values, ShiftDollar, (char)('A' + character - 1));
        }
        else if (character <= 31)
        {
            AddPair(values, ShiftPercent, (char)('A' + character - 27));
        }
        else if (character >= 'a' && character <= 'z')
        {
            AddPair(values, ShiftPlus, (char)('A' + character - 'a'));
        }
        else if (character == '!' || character == '"' || character == '#' || character == '&' || character == '\'' || character == '(' || character == ')' || character == '*' || character == ',')
        {
            int offset = character == '!' ? 0 : character == '"' ? 1 : character == '#' ? 2 : character == '&' ? 5 : character == '\'' ? 6 : character == '(' ? 7 : character == ')' ? 8 : character == '*' ? 9 : 11;
            AddPair(values, ShiftSlash, (char)('A' + offset));
        }
        else if (character == ':')
        {
            AddPair(values, ShiftSlash, 'Z');
        }
        else if (character >= ';' && character <= '?')
        {
            AddPair(values, ShiftPercent, (char)('F' + character - ';'));
        }
        else if (character == '@')
        {
            AddPair(values, ShiftPercent, 'V');
        }
        else if (character >= '[' && character <= '_')
        {
            AddPair(values, ShiftPercent, (char)('K' + character - '['));
        }
        else if (character == '`')
        {
            AddPair(values, ShiftPercent, 'W');
        }
        else if (character >= '{' && character <= '~')
        {
            AddPair(values, ShiftPercent, (char)('P' + character - '{'));
        }
        else if (character == 127)
        {
            AddPair(values, ShiftPercent, 'T');
        }
    }

    private static void AddPair(List<int> values, int shift, char letter)
    {
        values.Add(shift);
        values.Add(Symbols.IndexOf(letter));
    }
}
