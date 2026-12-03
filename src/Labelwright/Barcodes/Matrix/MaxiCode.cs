#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Labelwright.Barcodes;

internal static class MaxiCode
{
    private const int LatchA = 65527;
    private const int LatchB = 65528;
    private const int FirstShift = 65520;
    private const int PadValue = 33;
    private const char GroupSeparator = '\u001d';
    private const char RecordSeparator = '\u001e';

    private static readonly GaloisFieldRs.Field Field64 = new GaloisFieldRs.Field(0x43, 64);

    private static readonly int[] ShiftValueIn = { 59, 60, 61, 62 };

    private static readonly int[][] CharacterLookup = BuildLookup();

    private static readonly int[][] GridBits = ParseGrid();

    private static int[][] BuildLookup()
    {
        var lookup = new int[256][];
        for (int i = 0; i < 256; i++)
        {
            lookup[i] = new[] { -1, -1, -1, -1, -1 };
        }

        for (int set = 0; set < 5; set++)
        {
            for (int value = 0; value < 64; value++)
            {
                int character = MaxiCodeTables.Sets[set][value];
                if (character < 256)
                {
                    lookup[character][set] = value;
                }
            }
        }

        return lookup;
    }

    private static int[][] ParseGrid()
    {
        var grid = new int[HexGridSymbol.GridRows][];
        for (int row = 0; row < HexGridSymbol.GridRows; row++)
        {
            grid[row] = new int[HexGridSymbol.GridColumns];
            for (int column = 0; column < HexGridSymbol.GridColumns; column++)
            {
                grid[row][column] = Convert.ToInt32(MaxiCodeTables.GridRows[row].Substring(column * 3, 3), 16) - 3;
            }
        }

        return grid;
    }

    public static HexGridSymbol Encode(string fieldData, int mode)
    {
        string data = BarcodeLimits.ClampInput(fieldData);
        if (data.Length == 0 || mode < 2 || mode > 6)
        {
            return HexGridSymbol.Empty();
        }

        var codewords = new int[144];
        var message = new List<int>();
        int secondaryCapacity = mode == 5 ? 68 : 84;
        int effectiveMode = mode;
        if (mode == 2 || mode == 3)
        {
            if (!TryStructuredPrimary(data, ref effectiveMode, codewords, out string secondaryText))
            {
                return HexGridSymbol.Empty();
            }

            if (!EncodeText(secondaryText, message) || message.Count > secondaryCapacity)
            {
                return HexGridSymbol.Empty();
            }

            while (message.Count < secondaryCapacity)
            {
                message.Add(PadValue);
            }

            for (int i = 0; i < secondaryCapacity; i++)
            {
                codewords[20 + i] = message[i];
            }
        }
        else
        {
            if (!EncodeText(data, message) || message.Count > 9 + secondaryCapacity)
            {
                return HexGridSymbol.Empty();
            }

            while (message.Count < 9 + secondaryCapacity)
            {
                message.Add(PadValue);
            }

            codewords[0] = mode;
            for (int i = 0; i < 9; i++)
            {
                codewords[1 + i] = message[i];
            }

            for (int i = 0; i < secondaryCapacity; i++)
            {
                codewords[20 + i] = message[9 + i];
            }
        }

        AddPrimaryEcc(codewords);
        AddSecondaryEcc(codewords, secondaryCapacity);
        return Render(codewords, effectiveMode);
    }

    private static bool TryStructuredPrimary(string data, ref int mode, int[] codewords, out string secondary)
    {
        secondary = string.Empty;
        const string header = "[)>\u001e01\u001d96";
        int position = 0;
        if (data.StartsWith(header, StringComparison.Ordinal))
        {
            position = header.Length;
        }

        int zipEnd = data.IndexOf(GroupSeparator, position);
        if (zipEnd < 0)
        {
            return false;
        }

        int countryEnd = data.IndexOf(GroupSeparator, zipEnd + 1);
        if (countryEnd < 0)
        {
            return false;
        }

        int classEnd = data.IndexOf(GroupSeparator, countryEnd + 1);
        if (classEnd < 0)
        {
            classEnd = data.Length;
        }

        secondary = data.Substring(0, position) + (classEnd < data.Length ? data.Substring(classEnd + 1) : string.Empty);
        string zip = data.Substring(position, zipEnd - position);
        string country = data.Substring(zipEnd + 1, countryEnd - zipEnd - 1);
        string serviceClass = data.Substring(countryEnd + 1, classEnd - countryEnd - 1);
        if (!int.TryParse(country, NumberStyles.None, CultureInfo.InvariantCulture, out int countryValue) || countryValue > 999)
        {
            return false;
        }

        if (!int.TryParse(serviceClass, NumberStyles.None, CultureInfo.InvariantCulture, out int serviceValue) || serviceValue > 999)
        {
            return false;
        }

        if (zip.Length == 0 || zip.Length > 9)
        {
            return false;
        }

        bool numericZip = true;
        foreach (char character in zip)
        {
            if (character < '0' || character > '9')
            {
                numericZip = false;
                break;
            }
        }

        long stream;
        if (numericZip && mode == 2)
        {
            long zipValue = long.Parse(zip, CultureInfo.InvariantCulture);
            stream = 2L | (zipValue << 4) | ((long)zip.Length << 34) | ((long)countryValue << 40) | ((long)serviceValue << 50);
            mode = 2;
        }
        else
        {
            if (zip.Length > 6)
            {
                return false;
            }

            string padded = zip.ToUpperInvariant().PadRight(6, ' ');
            stream = 3L;
            for (int i = 0; i < 6; i++)
            {
                int value = padded[i] < 256 ? CharacterLookup[padded[i]][0] : -1;
                if (value < 0)
                {
                    return false;
                }

                stream |= (long)value << (4 + 6 * (5 - i));
            }

            stream |= ((long)countryValue << 40) | ((long)serviceValue << 50);
            mode = 3;
        }

        for (int i = 0; i < 10; i++)
        {
            codewords[i] = (int)((stream >> (6 * i)) & 0x3F);
        }

        return true;
    }

    private static bool EncodeText(string data, List<int> output)
    {
        int current = 0;
        for (int index = 0; index < data.Length; index++)
        {
            char character = data[index];
            if (character > 255)
            {
                return false;
            }

            int[] options = CharacterLookup[character];
            if (options[current] >= 0)
            {
                output.Add(options[current]);
                continue;
            }

            int other = current == 0 ? 1 : 0;
            if (options[other] >= 0)
            {
                bool nextStaysInOther = index + 1 < data.Length && data[index + 1] < 256 && CharacterLookup[data[index + 1]][other] >= 0 && CharacterLookup[data[index + 1]][current] < 0;
                if (nextStaysInOther)
                {
                    output.Add(63);
                    current = other;
                    output.Add(options[current]);
                }
                else
                {
                    output.Add(59);
                    output.Add(options[other]);
                }

                continue;
            }

            int shiftSet = -1;
            for (int set = 2; set < 5; set++)
            {
                if (options[set] >= 0)
                {
                    shiftSet = set;
                    break;
                }
            }

            if (shiftSet < 0)
            {
                return false;
            }

            output.Add(ShiftValueIn[shiftSet - 1]);
            output.Add(options[shiftSet]);
        }

        return true;
    }

    private static void AddPrimaryEcc(int[] codewords)
    {
        int[] generator = Field64.Generator(10, 1);
        int[] remainder = Field64.Remainder(codewords, 10, generator);
        for (int i = 0; i < 10; i++)
        {
            codewords[10 + i] = remainder[i];
        }
    }

    private static void AddSecondaryEcc(int[] codewords, int dataCount)
    {
        int eccCount = 124 - dataCount;
        int halfData = dataCount / 2;
        int halfEcc = eccCount / 2;
        int[] generator = Field64.Generator(halfEcc, 1);
        for (int half = 0; half < 2; half++)
        {
            var values = new int[halfData];
            for (int i = 0; i < halfData; i++)
            {
                values[i] = codewords[20 + 2 * i + half];
            }

            int[] remainder = Field64.Remainder(values, halfData, generator);
            for (int i = 0; i < halfEcc; i++)
            {
                codewords[20 + dataCount + 2 * i + half] = remainder[i];
            }
        }
    }

    private static HexGridSymbol Render(int[] codewords, int mode)
    {
        int rows = HexGridSymbol.GridRows;
        int columns = HexGridSymbol.GridColumns;
        var modules = new bool[rows * columns];
        var reserved = new bool[rows * columns];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int bit = GridBits[row][column];
                if (bit < 0)
                {
                    reserved[row * columns + column] = true;
                    continue;
                }

                int codeword = codewords[bit / 6];
                modules[row * columns + column] = ((codeword >> (5 - bit % 6)) & 1) != 0;
            }
        }

        return new HexGridSymbol(mode, modules, reserved);
    }
}
