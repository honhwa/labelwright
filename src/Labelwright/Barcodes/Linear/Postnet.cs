#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Postnet
{
    private static readonly string[] DigitPatterns =
    {
        "11000", "00011", "00101", "00110", "01001", "01010", "01100", "10001", "10010", "10100",
    };

    public static HeightBarSymbol Encode(string data, bool planet, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string digits = ModuleBits.DigitsOnly(BarcodeLimits.ClampInput(data));
        if (digits.Length == 0 || digits.Length > 64)
        {
            return HeightBarSymbol.Empty();
        }

        int sum = 0;
        foreach (char digit in digits)
        {
            sum += digit - '0';
        }

        digits += (char)('0' + (10 - sum % 10) % 10);
        var bars = new List<bool> { true };
        foreach (char digit in digits)
        {
            foreach (char bit in DigitPatterns[digit - '0'])
            {
                bars.Add(planet ? bit == '0' : bit == '1');
            }
        }

        bars.Add(true);
        int pitch = (width * 227 + 50) / 100;
        return new HeightBarSymbol
        {
            TallBars = bars.ToArray(),
            BarWidth = width,
            Pitch = pitch,
            TotalWidth = (bars.Count - 1) * pitch + width,
            Text = digits,
        };
    }
}
