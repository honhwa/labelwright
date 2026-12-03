#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace Labelwright.Barcodes;

internal sealed class Pdf417Options
{
    public int Columns;
    public int Rows;
    public int SecurityLevel;
    public bool Truncated;
    public int RowHeightModules = 3;
}

internal static class Pdf417
{
    private const int TextLatch = 900;
    private const int ByteLatch = 901;
    private const int NumericLatch = 902;
    private const int ByteLatchSixMultiple = 924;
    private const int MaxCodewords = 929;
    private const int MinimumNumericRun = 13;

    private static readonly int[][] Clusters = ParseClusters();

    private static readonly int[][] TextTables = BuildTextTables();

    private static int[][] ParseClusters()
    {
        string[] sources = { Pdf417Patterns.ClusterZero, Pdf417Patterns.ClusterThree, Pdf417Patterns.ClusterSix };
        var result = new int[3][];
        for (int cluster = 0; cluster < 3; cluster++)
        {
            result[cluster] = new int[929];
            for (int i = 0; i < 929; i++)
            {
                result[cluster][i] = Convert.ToInt32(sources[cluster].Substring(i * 5, 5), 16);
            }
        }

        return result;
    }

    private static int[][] BuildTextTables()
    {
        var tables = new int[4][];
        for (int i = 0; i < 4; i++)
        {
            tables[i] = new int[128];
            Array.Fill(tables[i], -1);
        }

        for (int i = 0; i < 26; i++)
        {
            tables[0]['A' + i] = i;
            tables[1]['a' + i] = i;
        }

        tables[0][' '] = 26;
        tables[1][' '] = 26;
        tables[2][' '] = 26;
        const string mixed = "0123456789&\r\t,:#-.$/+%*=^";
        for (int i = 0; i < mixed.Length; i++)
        {
            tables[2][mixed[i]] = i;
        }

        const string punctuation = ";<>@[\\]_`~!\r\t,:\n-.$/\"|*()?{}'";
        for (int i = 0; i < punctuation.Length; i++)
        {
            tables[3][punctuation[i]] = i;
        }

        return tables;
    }

    internal static int EccCodewordCount(int level)
    {
        return 2 << level;
    }

    internal static int[] GeneratorCoefficients(int level)
    {
        int count = EccCodewordCount(level);
        var polynomial = new int[count + 1];
        polynomial[0] = 1;
        int degree = 0;
        int root = 1;
        for (int i = 0; i < count; i++)
        {
            root = root * 3 % 929;
            for (int j = degree + 1; j >= 1; j--)
            {
                polynomial[j] = (polynomial[j - 1] + (929 - root) * polynomial[j]) % 929;
            }

            polynomial[0] = (929 - root) * polynomial[0] % 929;
            degree++;
        }

        var coefficients = new int[count];
        for (int i = 0; i < count; i++)
        {
            coefficients[i] = polynomial[i];
        }

        return coefficients;
    }

    internal static int[] ErrorCorrection(int[] data, int level)
    {
        int count = EccCodewordCount(level);
        int[] coefficients = GeneratorCoefficients(level);
        var ecc = new int[count];
        foreach (int value in data)
        {
            int t1 = (value + ecc[count - 1]) % 929;
            for (int j = count - 1; j >= 1; j--)
            {
                int t2 = t1 * coefficients[j] % 929;
                ecc[j] = (ecc[j - 1] + 929 - t2) % 929;
            }

            ecc[0] = (929 - t1 * coefficients[0] % 929) % 929;
        }

        var result = new int[count];
        for (int j = 0; j < count; j++)
        {
            int value = ecc[count - 1 - j];
            result[j] = value == 0 ? 0 : 929 - value;
        }

        return result;
    }

    private static bool IsTextByte(int value)
    {
        return (value >= 32 && value <= 126) || value == 9 || value == 10 || value == 13;
    }

    internal static List<int> Compact(byte[] data)
    {
        var codewords = new List<int>();
        int index = 0;
        bool firstSegment = true;
        bool inText = true;
        while (index < data.Length)
        {
            int digitRun = 0;
            while (index + digitRun < data.Length && data[index + digitRun] >= '0' && data[index + digitRun] <= '9')
            {
                digitRun++;
            }

            if (digitRun >= MinimumNumericRun)
            {
                codewords.Add(NumericLatch);
                CompactNumeric(codewords, data, index, digitRun);
                index += digitRun;
                inText = false;
                firstSegment = false;
                continue;
            }

            if (IsTextByte(data[index]))
            {
                int end = index;
                while (end < data.Length && IsTextByte(data[end]))
                {
                    int run = 0;
                    while (end + run < data.Length && data[end + run] >= '0' && data[end + run] <= '9')
                    {
                        run++;
                    }

                    if (run >= MinimumNumericRun)
                    {
                        break;
                    }

                    end += Math.Max(1, run);
                }

                if (!inText && !firstSegment)
                {
                    codewords.Add(TextLatch);
                }

                CompactText(codewords, data, index, end - index);
                inText = true;
                firstSegment = false;
                index = end;
                continue;
            }

            int binaryEnd = index;
            while (binaryEnd < data.Length && !IsTextByte(data[binaryEnd]))
            {
                binaryEnd++;
            }

            int length = binaryEnd - index;
            codewords.Add(length % 6 == 0 ? ByteLatchSixMultiple : ByteLatch);
            CompactBytes(codewords, data, index, length);
            inText = false;

            firstSegment = false;
            index = binaryEnd;
        }

        return codewords;
    }

    private static void CompactNumeric(List<int> codewords, byte[] data, int start, int count)
    {
        int offset = 0;
        while (offset < count)
        {
            int chunk = Math.Min(44, count - offset);
            var digits = new StringBuilder("1");
            for (int i = 0; i < chunk; i++)
            {
                digits.Append((char)data[start + offset + i]);
            }

            BigInteger value = BigInteger.Parse(digits.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            var group = new List<int>();
            while (value > 0)
            {
                value = BigInteger.DivRem(value, 900, out BigInteger remainder);
                group.Add((int)remainder);
            }

            group.Reverse();
            codewords.AddRange(group);
            offset += chunk;
        }
    }

    private static void CompactBytes(List<int> codewords, byte[] data, int start, int count)
    {
        int offset = 0;
        while (count - offset >= 6)
        {
            long value = 0;
            for (int i = 0; i < 6; i++)
            {
                value = value * 256 + data[start + offset + i];
            }

            var group = new int[5];
            for (int i = 4; i >= 0; i--)
            {
                group[i] = (int)(value % 900);
                value /= 900;
            }

            codewords.AddRange(group);
            offset += 6;
        }

        while (offset < count)
        {
            codewords.Add(data[start + offset]);
            offset++;
        }
    }

    private static void CompactText(List<int> codewords, byte[] data, int start, int count)
    {
        var values = new List<int>();
        int submode = 0;
        for (int i = 0; i < count; i++)
        {
            int character = data[start + i];
            if (TextTables[submode][character] >= 0)
            {
                values.Add(TextTables[submode][character]);
                continue;
            }

            if (submode == 1 && TextTables[0][character] >= 0)
            {
                values.Add(27);
                values.Add(TextTables[0][character]);
                continue;
            }

            if (submode != 3 && TextTables[3][character] >= 0 && TextTables[2][character] < 0)
            {
                values.Add(29);
                values.Add(TextTables[3][character]);
                continue;
            }

            int target = -1;
            foreach (int candidate in new[] { 0, 1, 2, 3 })
            {
                if (TextTables[candidate][character] >= 0)
                {
                    target = candidate;
                    break;
                }
            }

            AppendLatch(values, submode, target);
            submode = target;
            values.Add(TextTables[submode][character]);
        }

        if (values.Count % 2 == 1)
        {
            values.Add(29);
        }

        for (int i = 0; i < values.Count; i += 2)
        {
            codewords.Add(values[i] * 30 + values[i + 1]);
        }
    }

    private static void AppendLatch(List<int> values, int from, int to)
    {
        if (from == to)
        {
            return;
        }

        switch (from)
        {
            case 0:
                if (to == 1)
                {
                    values.Add(27);
                }
                else if (to == 2)
                {
                    values.Add(28);
                }
                else
                {
                    values.Add(28);
                    values.Add(25);
                }

                break;
            case 1:
                if (to == 0)
                {
                    values.Add(28);
                    values.Add(28);
                }
                else if (to == 2)
                {
                    values.Add(28);
                }
                else
                {
                    values.Add(28);
                    values.Add(25);
                }

                break;
            case 2:
                if (to == 0)
                {
                    values.Add(28);
                }
                else if (to == 1)
                {
                    values.Add(27);
                }
                else
                {
                    values.Add(25);
                }

                break;
            default:
                values.Add(29);
                if (to == 1)
                {
                    values.Add(27);
                }
                else if (to == 2)
                {
                    values.Add(28);
                }

                break;
        }
    }

    private static byte[] ToBytes(string text)
    {
        bool latin = true;
        foreach (char character in text)
        {
            if (character > 255)
            {
                latin = false;
                break;
            }
        }

        if (!latin)
        {
            return Encoding.UTF8.GetBytes(text);
        }

        var result = new byte[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            result[i] = (byte)text[i];
        }

        return result;
    }

    public static RectMatrixSymbol Encode(string fieldData, Pdf417Options options)
    {
        string text = BarcodeLimits.ClampInput(fieldData);
        if (text.Length == 0)
        {
            return RectMatrixSymbol.Empty();
        }

        List<int> data = Compact(ToBytes(text));
        int level = Math.Clamp(options.SecurityLevel, 0, 8);
        int ecc = EccCodewordCount(level);
        int needed = data.Count + 1 + ecc;
        if (needed > MaxCodewords)
        {
            return RectMatrixSymbol.Empty();
        }

        int columns = options.Columns > 0 ? Math.Min(30, options.Columns) : 0;
        int rows = options.Rows > 0 ? Math.Min(90, Math.Max(3, options.Rows)) : 0;
        if (columns == 0 && rows == 0)
        {
            ChooseDimensions(needed, options.Truncated, out columns, out rows);
        }
        else if (columns == 0)
        {
            columns = Math.Min(30, (needed + rows - 1) / rows);
        }

        if (rows == 0 || rows * columns < needed)
        {
            rows = Math.Max(3, (needed + columns - 1) / columns);
        }

        if (columns > 0 && rows * columns > MaxCodewords)
        {
            rows = MaxCodewords / columns;
        }

        if (columns <= 0 || columns > 30 || rows > 90 || rows < 3 || rows * columns < needed)
        {
            return RectMatrixSymbol.Empty();
        }

        int total = rows * columns;
        var codewords = new List<int>(total) { total - ecc };
        codewords.AddRange(data);
        while (codewords.Count < total - ecc)
        {
            codewords.Add(TextLatch);
        }

        int[] check = ErrorCorrection(codewords.ToArray(), level);
        codewords.AddRange(check);
        return Render(codewords, rows, columns, level, options);
    }

    private static void ChooseDimensions(int needed, bool truncated, out int columns, out int rows)
    {
        columns = 0;
        rows = 0;
        double bestScore = double.MaxValue;
        for (int candidate = 1; candidate <= 30; candidate++)
        {
            int candidateRows = Math.Max(3, (needed + candidate - 1) / candidate);
            if (candidateRows > 90)
            {
                continue;
            }

            double width = 17 * candidate + (truncated ? 35 : 69);
            double height = candidateRows * 3.0;
            double ratio = width / height;
            double waste = (candidateRows * candidate - needed) * 0.1;
            double score = Math.Abs(ratio - 3.0) + waste;
            if (score < bestScore)
            {
                bestScore = score;
                columns = candidate;
                rows = candidateRows;
            }
        }
    }

    private static RectMatrixSymbol Render(List<int> codewords, int rows, int columns, int level, Pdf417Options options)
    {
        int width = 17 * columns + (options.Truncated ? 35 : 69);
        var modules = new bool[width * rows];
        for (int row = 0; row < rows; row++)
        {
            int cluster = row % 3;
            int group = row / 3 * 30;
            int left;
            int right;
            switch (cluster)
            {
                case 0:
                    left = group + (rows - 1) / 3;
                    right = group + columns - 1;
                    break;
                case 1:
                    left = group + level * 3 + (rows - 1) % 3;
                    right = group + (rows - 1) / 3;
                    break;
                default:
                    left = group + columns - 1;
                    right = group + level * 3 + (rows - 1) % 3;
                    break;
            }

            int x = 0;
            x = Put(modules, width, row, x, 0x1FEA8, 17);
            x = Put(modules, width, row, x, Clusters[cluster][left], 17);
            for (int column = 0; column < columns; column++)
            {
                x = Put(modules, width, row, x, Clusters[cluster][codewords[row * columns + column]], 17);
            }

            if (options.Truncated)
            {
                Put(modules, width, row, x, 1, 1);
            }
            else
            {
                x = Put(modules, width, row, x, Clusters[cluster][right], 17);
                Put(modules, width, row, x, 0x3FA29, 18);
            }
        }

        return new RectMatrixSymbol(width, rows, modules) { RowHeightModules = Math.Max(1, options.RowHeightModules) };
    }

    private static int Put(bool[] modules, int width, int row, int x, int pattern, int bits)
    {
        for (int i = bits - 1; i >= 0; i--)
        {
            modules[row * width + x] = ((pattern >> i) & 1) != 0;
            x++;
        }

        return x;
    }
}
