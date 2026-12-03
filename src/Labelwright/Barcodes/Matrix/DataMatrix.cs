#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal sealed class DataMatrixOptions
{
    public int Quality = 200;
    public int Columns;
    public int Rows;
    public int FormatId = 6;
    public char Escape = '_';
    public bool Rectangular;
}

internal static class DataMatrix
{
    private const int Fnc1Item = -1;
    private const int LatchC40 = 230;
    private const int LatchBase256 = 231;
    private const int Fnc1Codeword = 232;
    private const int UpperShift = 235;
    private const int LatchText = 239;
    private const int Unlatch = 254;
    private const int PadCodeword = 129;
    private const int MaxItems = 4096;

    private sealed class SymbolSize
    {
        public bool Rectangular;
        public int DataCodewords;
        public int EccCodewords;
        public int RegionWidth;
        public int RegionHeight;
        public int RegionCount;
        public int Blocks;

        public int RegionsAcross => RegionCount == 1 ? 1 : RegionCount == 2 ? 2 : RegionCount == 4 ? 2 : RegionCount == 16 ? 4 : 6;

        public int RegionsDown => RegionCount == 2 ? 1 : RegionsAcross;

        public int Width => RegionsAcross * (RegionWidth + 2);

        public int Height => RegionsDown * (RegionHeight + 2);
    }

    private static readonly SymbolSize[] Sizes = BuildSizes();

    private static readonly GaloisFieldRs.Field Field256 = new GaloisFieldRs.Field(0x12D, 256);

    private static SymbolSize[] BuildSizes()
    {
        (bool Rect, int Data, int Ecc, int Width, int Height, int Regions, int Blocks)[] rows =
        {
            (false, 3, 5, 8, 8, 1, 1),
            (false, 5, 7, 10, 10, 1, 1),
            (true, 5, 7, 16, 6, 1, 1),
            (false, 8, 10, 12, 12, 1, 1),
            (true, 10, 11, 14, 6, 2, 1),
            (false, 12, 12, 14, 14, 1, 1),
            (true, 16, 14, 24, 10, 1, 1),
            (false, 18, 14, 16, 16, 1, 1),
            (false, 22, 18, 18, 18, 1, 1),
            (true, 22, 18, 16, 10, 2, 1),
            (false, 30, 20, 20, 20, 1, 1),
            (true, 32, 24, 16, 14, 2, 1),
            (false, 36, 24, 22, 22, 1, 1),
            (false, 44, 28, 24, 24, 1, 1),
            (true, 49, 28, 22, 14, 2, 1),
            (false, 62, 36, 14, 14, 4, 1),
            (false, 86, 42, 16, 16, 4, 1),
            (false, 114, 48, 18, 18, 4, 1),
            (false, 144, 56, 20, 20, 4, 1),
            (false, 174, 68, 22, 22, 4, 1),
            (false, 204, 84, 24, 24, 4, 2),
            (false, 280, 112, 14, 14, 16, 2),
            (false, 368, 144, 16, 16, 16, 4),
            (false, 456, 192, 18, 18, 16, 4),
            (false, 576, 224, 20, 20, 16, 4),
            (false, 696, 272, 22, 22, 16, 4),
            (false, 816, 336, 24, 24, 16, 6),
            (false, 1050, 408, 18, 18, 36, 6),
            (false, 1304, 496, 20, 20, 36, 8),
            (false, 1558, 620, 22, 22, 36, 10),
        };
        var result = new SymbolSize[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            result[i] = new SymbolSize
            {
                Rectangular = rows[i].Rect,
                DataCodewords = rows[i].Data,
                EccCodewords = rows[i].Ecc,
                RegionWidth = rows[i].Width,
                RegionHeight = rows[i].Height,
                RegionCount = rows[i].Regions,
                Blocks = rows[i].Blocks,
            };
        }

        return result;
    }

    internal static IReadOnlyList<(int Width, int Height, int Data, int Ecc, bool Rectangular)> SizeTable()
    {
        var list = new List<(int, int, int, int, bool)>();
        foreach (SymbolSize size in Sizes)
        {
            list.Add((size.Width, size.Height, size.DataCodewords, size.EccCodewords, size.Rectangular));
        }

        return list;
    }

    public static RectMatrixSymbol Encode(string fieldData, DataMatrixOptions options)
    {
        List<int> items = ParseItems(BarcodeLimits.ClampInput(fieldData), options.Escape);
        if (items.Count == 0)
        {
            return RectMatrixSymbol.Empty();
        }

        return EncodeItems(items, options);
    }

    internal static RectMatrixSymbol EncodeBytes(byte[] data, bool rectangular)
    {
        var items = new List<int>();
        foreach (byte value in data)
        {
            items.Add(value);
        }

        return EncodeItems(items, new DataMatrixOptions { Rectangular = rectangular });
    }

    private static RectMatrixSymbol EncodeItems(List<int> items, DataMatrixOptions options)
    {
        List<int>? best = null;
        bool bestEndsInLatch = false;
        foreach (int strategy in new[] { 0, 1, 2, 3 })
        {
            List<int>? candidate;
            bool endsInLatch = false;
            switch (strategy)
            {
                case 0:
                    candidate = EncodeAscii(items, 0);
                    break;
                case 1:
                    candidate = EncodeC40(items, false, out endsInLatch);
                    break;
                case 2:
                    candidate = EncodeC40(items, true, out endsInLatch);
                    break;
                default:
                    candidate = EncodeBase256(items);
                    break;
            }

            if (candidate != null && (best == null || candidate.Count < best.Count))
            {
                best = candidate;
                bestEndsInLatch = endsInLatch;
            }
        }

        if (best == null)
        {
            return RectMatrixSymbol.Empty();
        }

        SymbolSize? size = ChooseSize(best.Count, options);
        if (size == null)
        {
            return RectMatrixSymbol.Empty();
        }

        if (bestEndsInLatch && best.Count < size.DataCodewords)
        {
            best.Add(Unlatch);
        }

        bool firstPad = true;
        while (best.Count < size.DataCodewords)
        {
            best.Add(firstPad ? PadCodeword : Randomize253(PadCodeword, best.Count + 1));
            firstPad = false;
        }

        return Render(best.ToArray(), size);
    }

    private static int Randomize253(int baseValue, int position)
    {
        int pseudoRandom = 149 * position % 253 + 1;
        int value = baseValue + pseudoRandom;
        return value > 254 ? value - 254 : value;
    }

    private static SymbolSize? ChooseSize(int codewords, DataMatrixOptions options)
    {
        if (options.Columns > 0 || options.Rows > 0)
        {
            foreach (SymbolSize size in Sizes)
            {
                bool columnsMatch = options.Columns <= 0 || size.Width == options.Columns;
                bool rowsMatch = options.Rows <= 0 || size.Height == options.Rows;
                if (columnsMatch && rowsMatch && size.DataCodewords >= codewords)
                {
                    return size;
                }
            }
        }

        SymbolSize? bestSize = null;
        foreach (SymbolSize size in Sizes)
        {
            if (size.Rectangular != options.Rectangular || size.DataCodewords < codewords)
            {
                continue;
            }

            if (bestSize == null || size.DataCodewords < bestSize.DataCodewords)
            {
                bestSize = size;
            }
        }

        return bestSize;
    }

    private static List<int> ParseItems(string text, char escape)
    {
        var items = new List<int>();
        bool allLatin = true;
        foreach (char character in text)
        {
            if (character > 255)
            {
                allLatin = false;
                break;
            }
        }

        var bytes = new List<int>();
        if (allLatin)
        {
            foreach (char character in text)
            {
                bytes.Add(character);
            }
        }
        else
        {
            foreach (byte value in Encoding.UTF8.GetBytes(text))
            {
                bytes.Add(value);
            }
        }

        int index = 0;
        while (index < bytes.Count && items.Count < MaxItems)
        {
            int current = bytes[index];
            if (allLatin && current == escape && index + 1 < bytes.Count)
            {
                int next = bytes[index + 1];
                if (next == '1')
                {
                    items.Add(Fnc1Item);
                    index += 2;
                    continue;
                }

                if (next == escape)
                {
                    items.Add(escape);
                    index += 2;
                    continue;
                }

                if (next == 'd' && AreDigits(bytes, index + 2, 3))
                {
                    int value = (bytes[index + 2] - '0') * 100 + (bytes[index + 3] - '0') * 10 + (bytes[index + 4] - '0');
                    if (value <= 255)
                    {
                        items.Add(value);
                    }

                    index += 5;
                    continue;
                }

                index += 2;
                continue;
            }

            items.Add(current);
            index++;
        }

        return items;
    }

    private static bool AreDigits(List<int> bytes, int start, int count)
    {
        if (start + count > bytes.Count)
        {
            return false;
        }

        for (int i = start; i < start + count; i++)
        {
            if (bytes[i] < '0' || bytes[i] > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static List<int> EncodeAscii(List<int> items, int from)
    {
        var output = new List<int>();
        int index = from;
        while (index < items.Count)
        {
            int item = items[index];
            if (item == Fnc1Item)
            {
                output.Add(Fnc1Codeword);
                index++;
            }
            else if (item >= '0' && item <= '9' && index + 1 < items.Count && items[index + 1] >= '0' && items[index + 1] <= '9')
            {
                output.Add(130 + (item - '0') * 10 + (items[index + 1] - '0'));
                index += 2;
            }
            else if (item < 128)
            {
                output.Add(item + 1);
                index++;
            }
            else
            {
                output.Add(UpperShift);
                output.Add(item - 128 + 1);
                index++;
            }
        }

        return output;
    }

    private static void AppendC40Values(List<int> values, int item, bool text)
    {
        if (item >= 128)
        {
            values.Add(1);
            values.Add(30);
            item -= 128;
        }

        if (item == ' ')
        {
            values.Add(3);
        }
        else if (item >= '0' && item <= '9')
        {
            values.Add(item - '0' + 4);
        }
        else if (!text && item >= 'A' && item <= 'Z')
        {
            values.Add(item - 'A' + 14);
        }
        else if (text && item >= 'a' && item <= 'z')
        {
            values.Add(item - 'a' + 14);
        }
        else if (item < 32)
        {
            values.Add(0);
            values.Add(item);
        }
        else if (item >= '!' && item <= '/')
        {
            values.Add(1);
            values.Add(item - '!');
        }
        else if (item >= ':' && item <= '@')
        {
            values.Add(1);
            values.Add(item - ':' + 15);
        }
        else if (item >= '[' && item <= '_')
        {
            values.Add(1);
            values.Add(item - '[' + 22);
        }
        else if (item == '`')
        {
            values.Add(2);
            values.Add(0);
        }
        else if (!text && item >= 'a' && item <= 'z')
        {
            values.Add(2);
            values.Add(item - 'a' + 1);
        }
        else if (text && item >= 'A' && item <= 'Z')
        {
            values.Add(2);
            values.Add(item - 'A' + 1);
        }
        else
        {
            values.Add(2);
            values.Add(item - '{' + 27);
        }
    }

    private static List<int>? EncodeC40(List<int> items, bool text, out bool endsInLatch)
    {
        endsInLatch = true;
        var output = new List<int> { text ? LatchText : LatchC40 };
        var pending = new List<int>();
        int cleanItem = 0;
        int cleanLength = output.Count;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == Fnc1Item)
            {
                pending.Add(1);
                pending.Add(27);
            }
            else
            {
                AppendC40Values(pending, items[i], text);
            }

            while (pending.Count >= 3)
            {
                int packed = 1600 * pending[0] + 40 * pending[1] + pending[2] + 1;
                output.Add(packed / 256);
                output.Add(packed % 256);
                pending.RemoveRange(0, 3);
            }

            if (pending.Count == 0)
            {
                cleanItem = i + 1;
                cleanLength = output.Count;
            }
        }

        if (pending.Count == 0)
        {
            return output;
        }

        output.RemoveRange(cleanLength, output.Count - cleanLength);
        output.Add(Unlatch);
        output.AddRange(EncodeAscii(items, cleanItem));
        endsInLatch = false;
        return output;
    }

    private static List<int>? EncodeBase256(List<int> items)
    {
        var raw = new List<int>();
        foreach (int item in items)
        {
            raw.Add(item == Fnc1Item ? 29 : item);
        }

        var field = new List<int>();
        if (raw.Count <= 249)
        {
            field.Add(raw.Count);
        }
        else
        {
            field.Add(raw.Count / 250 + 249);
            field.Add(raw.Count % 250);
        }

        field.AddRange(raw);
        var output = new List<int> { LatchBase256 };
        foreach (int value in field)
        {
            int position = output.Count + 1;
            int scrambled = value + 149 * position % 255 + 1;
            output.Add(scrambled > 255 ? scrambled - 256 : scrambled);
        }

        return output;
    }

    private static RectMatrixSymbol Render(int[] dataCodewords, SymbolSize size)
    {
        int[] codewords = AddEcc(dataCodewords, size);
        int mappingWidth = size.RegionsAcross * size.RegionWidth;
        int mappingHeight = size.RegionsDown * size.RegionHeight;
        int[] placement = Place(codewords, mappingWidth, mappingHeight);

        int width = size.Width;
        int height = size.Height;
        var modules = new bool[width * height];
        for (int regionY = 0; regionY < size.RegionsDown; regionY++)
        {
            for (int regionX = 0; regionX < size.RegionsAcross; regionX++)
            {
                int originX = regionX * (size.RegionWidth + 2);
                int originY = regionY * (size.RegionHeight + 2);
                int regionOuterWidth = size.RegionWidth + 2;
                int regionOuterHeight = size.RegionHeight + 2;
                for (int x = 0; x < regionOuterWidth; x++)
                {
                    modules[originY * width + originX + x] = x % 2 == 0;
                    modules[(originY + regionOuterHeight - 1) * width + originX + x] = true;
                }

                for (int y = 0; y < regionOuterHeight; y++)
                {
                    modules[(originY + y) * width + originX] = true;
                    modules[(originY + y) * width + originX + regionOuterWidth - 1] = y % 2 == 1;
                }

                modules[originY * width + originX + regionOuterWidth - 1] = false;
                modules[(originY + regionOuterHeight - 1) * width + originX + regionOuterWidth - 1] = true;
                for (int y = 0; y < size.RegionHeight; y++)
                {
                    for (int x = 0; x < size.RegionWidth; x++)
                    {
                        int source = (regionY * size.RegionHeight + y) * mappingWidth + regionX * size.RegionWidth + x;
                        modules[(originY + 1 + y) * width + originX + 1 + x] = placement[source] == 1;
                    }
                }
            }
        }

        return new RectMatrixSymbol(width, height, modules);
    }

    private static int[] AddEcc(int[] data, SymbolSize size)
    {
        GaloisFieldRs.Field field = Field256;
        int blocks = size.Blocks;
        int eccPerBlock = size.EccCodewords / blocks;
        int[] generator = field.Generator(eccPerBlock, 1);
        var result = new int[data.Length + size.EccCodewords];
        Array.Copy(data, result, data.Length);
        for (int block = 0; block < blocks; block++)
        {
            var blockData = new List<int>();
            for (int i = block; i < data.Length; i += blocks)
            {
                blockData.Add(data[i]);
            }

            int[] remainder = field.Remainder(blockData.ToArray(), blockData.Count, generator);
            for (int i = 0; i < eccPerBlock; i++)
            {
                result[data.Length + block + i * blocks] = remainder[i];
            }
        }

        return result;
    }

    private static int[] Place(int[] codewords, int columns, int rows)
    {
        var grid = new int[columns * rows];
        Array.Fill(grid, -1);
        int position = 0;
        int row = 4;
        int column = 0;

        void Module(int moduleRow, int moduleColumn, int codewordIndex, int bit)
        {
            if (moduleRow < 0)
            {
                moduleRow += rows;
                moduleColumn += 4 - (rows + 4) % 8;
            }

            if (moduleColumn < 0)
            {
                moduleColumn += columns;
                moduleRow += 4 - (columns + 4) % 8;
            }

            int value = codewordIndex < codewords.Length ? codewords[codewordIndex] : 0;
            grid[moduleRow * columns + moduleColumn] = (value & (1 << (8 - bit))) != 0 ? 1 : 0;
        }

        void Utah(int r, int c, int p)
        {
            Module(r - 2, c - 2, p, 1);
            Module(r - 2, c - 1, p, 2);
            Module(r - 1, c - 2, p, 3);
            Module(r - 1, c - 1, p, 4);
            Module(r - 1, c, p, 5);
            Module(r, c - 2, p, 6);
            Module(r, c - 1, p, 7);
            Module(r, c, p, 8);
        }

        void Corner1(int p)
        {
            Module(rows - 1, 0, p, 1);
            Module(rows - 1, 1, p, 2);
            Module(rows - 1, 2, p, 3);
            Module(0, columns - 2, p, 4);
            Module(0, columns - 1, p, 5);
            Module(1, columns - 1, p, 6);
            Module(2, columns - 1, p, 7);
            Module(3, columns - 1, p, 8);
        }

        void Corner2(int p)
        {
            Module(rows - 3, 0, p, 1);
            Module(rows - 2, 0, p, 2);
            Module(rows - 1, 0, p, 3);
            Module(0, columns - 4, p, 4);
            Module(0, columns - 3, p, 5);
            Module(0, columns - 2, p, 6);
            Module(0, columns - 1, p, 7);
            Module(1, columns - 1, p, 8);
        }

        void Corner3(int p)
        {
            Module(rows - 3, 0, p, 1);
            Module(rows - 2, 0, p, 2);
            Module(rows - 1, 0, p, 3);
            Module(0, columns - 2, p, 4);
            Module(0, columns - 1, p, 5);
            Module(1, columns - 1, p, 6);
            Module(2, columns - 1, p, 7);
            Module(3, columns - 1, p, 8);
        }

        void Corner4(int p)
        {
            Module(rows - 1, 0, p, 1);
            Module(rows - 1, columns - 1, p, 2);
            Module(0, columns - 3, p, 3);
            Module(0, columns - 2, p, 4);
            Module(0, columns - 1, p, 5);
            Module(1, columns - 3, p, 6);
            Module(1, columns - 2, p, 7);
            Module(1, columns - 1, p, 8);
        }

        do
        {
            if (row == rows && column == 0)
            {
                Corner1(position++);
            }

            if (row == rows - 2 && column == 0 && columns % 4 != 0)
            {
                Corner2(position++);
            }

            if (row == rows - 2 && column == 0 && columns % 8 == 4)
            {
                Corner3(position++);
            }

            if (row == rows + 4 && column == 2 && columns % 8 == 0)
            {
                Corner4(position++);
            }

            do
            {
                if (row < rows && column >= 0 && grid[row * columns + column] < 0)
                {
                    Utah(row, column, position++);
                }

                row -= 2;
                column += 2;
            }
            while (row >= 0 && column < columns);

            row++;
            column += 3;
            do
            {
                if (row >= 0 && column < columns && grid[row * columns + column] < 0)
                {
                    Utah(row, column, position++);
                }

                row += 2;
                column -= 2;
            }
            while (row < rows && column >= 0);

            row += 3;
            column++;
        }
        while (row < rows || column < columns);

        if (grid[rows * columns - 1] < 0)
        {
            grid[rows * columns - 1] = 1;
            grid[rows * columns - columns - 2] = 1;
        }

        for (int i = 0; i < grid.Length; i++)
        {
            if (grid[i] < 0)
            {
                grid[i] = 0;
            }
        }

        return grid;
    }
}
