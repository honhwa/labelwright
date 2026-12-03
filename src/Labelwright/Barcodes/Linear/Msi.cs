#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Msi
{
    public static LinearSymbol Encode(string data, char checkMode, bool printCheck, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(data));
        if (digits.Length == 0)
        {
            return LinearSymbol.Empty();
        }

        string withCheck = digits;
        switch (char.ToUpperInvariant(checkMode))
        {
            case 'B':
                withCheck += Mod10(withCheck);
                break;
            case 'C':
                withCheck += Mod11(withCheck);
                break;
            case 'D':
                withCheck += Mod11(withCheck);
                withCheck += Mod10(withCheck);
                break;
        }

        var runs = new List<int> { wide, narrow };
        foreach (char digit in withCheck)
        {
            int value = digit - '0';
            for (int bit = 3; bit >= 0; bit--)
            {
                bool one = ((value >> bit) & 1) != 0;
                runs.Add(one ? wide : narrow);
                runs.Add(one ? narrow : wide);
            }
        }

        runs.Add(narrow);
        runs.Add(wide);
        runs.Add(narrow);
        return LinearSymbol.FromRuns(runs, printCheck ? withCheck : digits);
    }

    internal static string Mod10(string digits)
    {
        int sum = 0;
        int carry = 0;
        for (int i = digits.Length - 1, position = 0; i >= 0; i--, position++)
        {
            int value = digits[i] - '0';
            if (position % 2 == 0)
            {
                int doubled = value * 2 + carry;
                sum += doubled % 10;
                carry = doubled / 10;
            }
            else
            {
                sum += value;
            }
        }

        sum += carry;
        return ((10 - sum % 10) % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static string Mod11(string digits)
    {
        int sum = 0;
        int weight = 2;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            sum += (digits[i] - '0') * weight;
            weight = weight == 7 ? 2 : weight + 1;
        }

        int check = (11 - sum % 11) % 11;
        return check == 10 ? "10" : check.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
