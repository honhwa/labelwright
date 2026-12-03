#nullable enable
using System.Text;

namespace Labelwright.Barcodes;

internal static class EanUpc
{
    private static readonly string[] OddPatterns =
    {
        "0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011",
    };

    private static readonly string[] EvenPatterns = BuildEvenPatterns();

    private static readonly string[] RightPatterns = BuildRightPatterns();

    private static readonly string[] Ean13Parity =
    {
        "OOOOOO", "OOEOEE", "OOEEOE", "OOEEEO", "OEOOEE", "OEEOOE", "OEEEOO", "OEOEOE", "OEOEEO", "OEEOEO",
    };

    private static readonly string[] UpcEParity =
    {
        "EEEOOO", "EEOEOO", "EEOOEO", "EEOOOE", "EOEEOO", "EOOEEO", "EOOOEE", "EOEOEO", "EOEOOE", "EOOEOE",
    };

    private static readonly string[] FiveDigitAddOnParity =
    {
        "EEOOO", "EOEOO", "EOOEO", "EOOOE", "OEEOO", "OOEEO", "OOOEE", "OEOEO", "OEOOE", "OOEOE",
    };

    private static readonly string[] TwoDigitAddOnParity = { "OO", "OE", "EO", "EE" };

    private static string[] BuildRightPatterns()
    {
        var result = new string[10];
        for (int i = 0; i < 10; i++)
        {
            var builder = new StringBuilder();
            foreach (char bit in OddPatterns[i])
            {
                builder.Append(bit == '0' ? '1' : '0');
            }

            result[i] = builder.ToString();
        }

        return result;
    }

    private static string[] BuildEvenPatterns()
    {
        string[] right = BuildRightPatterns();
        var result = new string[10];
        for (int i = 0; i < 10; i++)
        {
            char[] reversed = right[i].ToCharArray();
            System.Array.Reverse(reversed);
            result[i] = new string(reversed);
        }

        return result;
    }

    private static string Digit(char parity, int digit)
    {
        return parity == 'O' ? OddPatterns[digit] : EvenPatterns[digit];
    }

    internal static int Mod10Weighted(string digits, bool firstWeightThree)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            bool triple = firstWeightThree ? i % 2 == 0 : i % 2 == 1;
            sum += (digits[i] - '0') * (triple ? 3 : 1);
        }

        return (10 - sum % 10) % 10;
    }

    private static string Normalize(string input, int dataDigits)
    {
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(input));
        if (digits.Length == 0)
        {
            return string.Empty;
        }

        if (digits.Length > dataDigits)
        {
            digits = digits.Substring(0, dataDigits);
        }

        return digits.PadLeft(dataDigits, '0');
    }

    private static GuardedLinearSymbol Build(string bits, int moduleWidth, string text, bool[] extendedModules, TextGroup[] groups)
    {
        LinearSymbol symbol = ModuleBits.ToSymbol(bits, moduleWidth, text, extendedModules, out bool[] extendedRuns);
        return new GuardedLinearSymbol { Symbol = symbol, ExtendedRuns = extendedRuns, TextGroups = groups };
    }

    private static TextGroup Group(string text, int moduleStart, int moduleCount, int moduleWidth)
    {
        return new TextGroup { Text = text, X = moduleStart * moduleWidth, Width = moduleCount * moduleWidth };
    }

    public static GuardedLinearSymbol EncodeEan13(string data, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = Normalize(data, 12);
        if (digits.Length == 0)
        {
            return GuardedLinearSymbol.Empty();
        }

        digits += (char)('0' + Mod10Weighted(digits, false));
        string parity = Ean13Parity[digits[0] - '0'];
        var bits = new StringBuilder("101");
        for (int i = 0; i < 6; i++)
        {
            bits.Append(Digit(parity[i], digits[i + 1] - '0'));
        }

        bits.Append("01010");
        for (int i = 7; i < 13; i++)
        {
            bits.Append(RightPatterns[digits[i] - '0']);
        }

        bits.Append("101");
        bool[] extended = ModuleBits.Range(95, (0, 2), (45, 49), (92, 94));
        TextGroup[] groups =
        {
            Group(digits.Substring(0, 1), -9, 7, width),
            Group(digits.Substring(1, 6), 3, 42, width),
            Group(digits.Substring(7, 6), 50, 42, width),
        };
        return Build(bits.ToString(), width, digits, extended, groups);
    }

    public static GuardedLinearSymbol EncodeEan8(string data, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = Normalize(data, 7);
        if (digits.Length == 0)
        {
            return GuardedLinearSymbol.Empty();
        }

        digits += (char)('0' + Mod10Weighted(digits, true));
        var bits = new StringBuilder("101");
        for (int i = 0; i < 4; i++)
        {
            bits.Append(OddPatterns[digits[i] - '0']);
        }

        bits.Append("01010");
        for (int i = 4; i < 8; i++)
        {
            bits.Append(RightPatterns[digits[i] - '0']);
        }

        bits.Append("101");
        bool[] extended = ModuleBits.Range(67, (0, 2), (31, 35), (64, 66));
        TextGroup[] groups =
        {
            Group(digits.Substring(0, 4), 3, 28, width),
            Group(digits.Substring(4, 4), 36, 28, width),
        };
        return Build(bits.ToString(), width, digits, extended, groups);
    }

    public static GuardedLinearSymbol EncodeUpcA(string data, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = Normalize(data, 11);
        if (digits.Length == 0)
        {
            return GuardedLinearSymbol.Empty();
        }

        digits += (char)('0' + Mod10Weighted(digits, true));
        var bits = new StringBuilder("101");
        for (int i = 0; i < 6; i++)
        {
            bits.Append(OddPatterns[digits[i] - '0']);
        }

        bits.Append("01010");
        for (int i = 6; i < 12; i++)
        {
            bits.Append(RightPatterns[digits[i] - '0']);
        }

        bits.Append("101");
        bool[] extended = ModuleBits.Range(95, (0, 2), (3, 9), (45, 49), (85, 91), (92, 94));
        TextGroup[] groups =
        {
            Group(digits.Substring(0, 1), -9, 7, width),
            Group(digits.Substring(1, 5), 10, 35, width),
            Group(digits.Substring(6, 5), 50, 35, width),
            Group(digits.Substring(11, 1), 96, 7, width),
        };
        return Build(bits.ToString(), width, digits, extended, groups);
    }

    internal static string ExpandUpcE(string numberSystem, string six)
    {
        char last = six[5];
        string body;
        if (last <= '2')
        {
            body = six.Substring(0, 2) + last + "0000" + six.Substring(2, 3);
        }
        else if (last == '3')
        {
            body = six.Substring(0, 3) + "00000" + six.Substring(3, 2);
        }
        else if (last == '4')
        {
            body = six.Substring(0, 4) + "00000" + six.Substring(4, 1);
        }
        else
        {
            body = six.Substring(0, 5) + "0000" + last;
        }

        return numberSystem + body;
    }

    public static GuardedLinearSymbol EncodeUpcE(string data, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(data));
        if (digits.Length == 0)
        {
            return GuardedLinearSymbol.Empty();
        }

        string numberSystem = "0";
        string six;
        if (digits.Length >= 7)
        {
            numberSystem = digits[0] == '1' ? "1" : "0";
            six = digits.Substring(1, 6);
        }
        else
        {
            six = digits.PadLeft(6, '0');
        }

        string expanded = ExpandUpcE(numberSystem, six);
        int check = Mod10Weighted(expanded, true);
        string parity = UpcEParity[check];
        if (numberSystem == "1")
        {
            var inverted = new StringBuilder();
            foreach (char value in parity)
            {
                inverted.Append(value == 'O' ? 'E' : 'O');
            }

            parity = inverted.ToString();
        }

        var bits = new StringBuilder("101");
        for (int i = 0; i < 6; i++)
        {
            bits.Append(Digit(parity[i], six[i] - '0'));
        }

        bits.Append("010101");
        bool[] extended = ModuleBits.Range(51, (0, 2), (45, 50));
        string full = numberSystem + six + (char)('0' + check);
        TextGroup[] groups =
        {
            Group(numberSystem, -9, 7, width),
            Group(six, 3, 42, width),
            Group(((char)('0' + check)).ToString(), 52, 7, width),
        };
        return Build(bits.ToString(), width, full, extended, groups);
    }

    public static GuardedLinearSymbol EncodeAddOn(string data, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(data));
        if (digits.Length == 0)
        {
            return GuardedLinearSymbol.Empty();
        }

        string parity;
        if (digits.Length <= 2)
        {
            digits = digits.PadLeft(2, '0');
            parity = TwoDigitAddOnParity[int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) % 4];
        }
        else
        {
            digits = digits.Length > 5 ? digits.Substring(0, 5) : digits.PadLeft(5, '0');
            int sum = 3 * ((digits[0] - '0') + (digits[2] - '0') + (digits[4] - '0')) + 9 * ((digits[1] - '0') + (digits[3] - '0'));
            parity = FiveDigitAddOnParity[sum % 10];
        }

        var bits = new StringBuilder("1011");
        for (int i = 0; i < digits.Length; i++)
        {
            if (i > 0)
            {
                bits.Append("01");
            }

            bits.Append(Digit(parity[i], digits[i] - '0'));
        }

        TextGroup[] groups = { Group(digits, 4, bits.Length - 4, width) };
        GuardedLinearSymbol result = Build(bits.ToString(), width, digits, new bool[bits.Length], groups);
        result.TextAbove = true;
        return result;
    }
}
