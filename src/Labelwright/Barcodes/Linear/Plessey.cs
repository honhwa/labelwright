#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Plessey
{
    private static readonly int[] Generator = { 1, 1, 1, 1, 0, 1, 0, 0, 1 };

    public static LinearSymbol Encode(string data, bool printCheck, int moduleWidth, double ratio)
    {
        int narrow = BarcodeLimits.ClampModuleWidth(moduleWidth);
        int wide = BarcodeLimits.WideWidth(narrow, BarcodeLimits.ClampRatio(ratio));
        var values = new List<int>();
        var text = new StringBuilder();
        foreach (char character in BarcodeLimits.ClampInput(data))
        {
            char upper = character >= 'a' && character <= 'f' ? (char)(character - 32) : character;
            int value = upper >= '0' && upper <= '9' ? upper - '0' : upper >= 'A' && upper <= 'F' ? upper - 'A' + 10 : -1;
            if (value >= 0)
            {
                values.Add(value);
                text.Append(upper);
            }
        }

        if (values.Count == 0)
        {
            return LinearSymbol.Empty();
        }

        var stream = new int[values.Count * 4 + 8];
        for (int i = 0; i < values.Count; i++)
        {
            for (int bit = 0; bit < 4; bit++)
            {
                stream[i * 4 + bit] = (values[i] >> bit) & 1;
            }
        }

        for (int i = 0; i < values.Count * 4; i++)
        {
            if (stream[i] == 1)
            {
                for (int j = 0; j < Generator.Length; j++)
                {
                    stream[i + j] ^= Generator[j];
                }
            }
        }

        var bits = new List<int> { 1, 1, 0, 1 };
        for (int i = 0; i < values.Count * 4; i++)
        {
            bits.Add(((values[i / 4] >> (i % 4)) & 1));
        }

        for (int i = values.Count * 4; i < values.Count * 4 + 8; i++)
        {
            bits.Add(stream[i]);
        }

        var runs = new List<int>();
        foreach (int bit in bits)
        {
            runs.Add(bit == 1 ? wide : narrow);
            runs.Add(bit == 1 ? narrow : wide);
        }

        ModuleBits.AppendElements(runs, "wwnwnnwnw", narrow, wide);
        string visible = text.ToString();
        if (printCheck)
        {
            int checkValueHigh = 0;
            int checkValueLow = 0;
            for (int i = 0; i < 4; i++)
            {
                checkValueHigh |= stream[values.Count * 4 + i] << i;
                checkValueLow |= stream[values.Count * 4 + 4 + i] << i;
            }

            visible += "0123456789ABCDEF"[checkValueHigh].ToString() + "0123456789ABCDEF"[checkValueLow];
        }

        return LinearSymbol.FromRuns(runs, visible);
    }
}
