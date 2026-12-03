using System.Text;
using Labelwright.Barcodes;

namespace Labelwright.Barcodes.Tests;

internal sealed class QrReadResult
{
    public int Version;
    public QrLevel Level;
    public int Mask;
    public int FormatWord;
    public byte[] DataCodewords = Array.Empty<byte>();
    public bool SyndromesZero;
    public string Payload = string.Empty;
}

internal static class QrTestReader
{
    private static readonly int[] GfExp = new int[512];
    private static readonly int[] GfLog = new int[256];

    static QrTestReader()
    {
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            GfExp[i] = x;
            GfLog[x] = i;
            x <<= 1;
            if ((x & 0x100) != 0)
            {
                x ^= 0x11D;
            }
        }

        for (int i = 255; i < 512; i++)
        {
            GfExp[i] = GfExp[i - 255];
        }
    }

    private static int GfMul(int a, int b)
    {
        return a == 0 || b == 0 ? 0 : GfExp[GfLog[a] + GfLog[b]];
    }

    public static bool[,] FunctionMap(int version)
    {
        int size = 17 + 4 * version;
        var map = new bool[size, size];
        for (int y = 0; y < 9; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                map[x, y] = true;
            }
        }

        for (int y = 0; y < 9; y++)
        {
            for (int x = size - 8; x < size; x++)
            {
                map[x, y] = true;
                map[y, x] = true;
            }
        }

        for (int i = 0; i < size; i++)
        {
            map[6, i] = true;
            map[i, 6] = true;
        }

        int[] positions = AlignmentPositions(version);
        for (int i = 0; i < positions.Length; i++)
        {
            for (int j = 0; j < positions.Length; j++)
            {
                bool overlapsFinder = (i == 0 && j == 0) || (i == 0 && j == positions.Length - 1) || (i == positions.Length - 1 && j == 0);
                if (overlapsFinder)
                {
                    continue;
                }

                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        map[positions[i] + dx, positions[j] + dy] = true;
                    }
                }
            }
        }

        if (version >= 7)
        {
            for (int a = 0; a < 6; a++)
            {
                for (int b = size - 11; b < size - 8; b++)
                {
                    map[a, b] = true;
                    map[b, a] = true;
                }
            }
        }

        return map;
    }

    public static int[] AlignmentPositions(int version)
    {
        if (version == 1)
        {
            return Array.Empty<int>();
        }

        int count = version / 7 + 2;
        int size = 17 + 4 * version;
        int step = version == 32 ? 26 : (int)Math.Ceiling((size - 13) / (double)(count - 1) / 2.0) * 2;
        var positions = new int[count];
        positions[0] = 6;
        for (int i = count - 1; i >= 1; i--)
        {
            positions[i] = size - 7 - (count - 1 - i) * step;
        }

        return positions;
    }

    private static bool Mask(int mask, int x, int y)
    {
        return mask switch
        {
            0 => (y + x) % 2 == 0,
            1 => y % 2 == 0,
            2 => x % 3 == 0,
            3 => (y + x) % 3 == 0,
            4 => (y / 2 + x / 3) % 2 == 0,
            5 => (y * x) % 2 + (y * x) % 3 == 0,
            6 => ((y * x) % 2 + (y * x) % 3) % 2 == 0,
            _ => ((y + x) % 2 + (y * x) % 3) % 2 == 0,
        };
    }

    public static int[] FormatWordsFromReference()
    {
        var words = new int[32];
        for (int data = 0; data < 32; data++)
        {
            int remainder = data << 10;
            for (int bit = 14; bit >= 10; bit--)
            {
                if (((remainder >> bit) & 1) != 0)
                {
                    remainder ^= 0x537 << (bit - 10);
                }
            }

            words[data] = ((data << 10) | remainder) ^ 0x5412;
        }

        return words;
    }

    public static QrReadResult? Read(MatrixSymbol symbol)
    {
        int size = symbol.Size;
        if (size < 21 || (size - 17) % 4 != 0)
        {
            return null;
        }

        int version = (size - 17) / 4;
        var firstCopy = 0;
        for (int i = 0; i <= 5; i++)
        {
            firstCopy |= (symbol.Get(8, i) ? 1 : 0) << i;
        }

        firstCopy |= (symbol.Get(8, 7) ? 1 : 0) << 6;
        firstCopy |= (symbol.Get(8, 8) ? 1 : 0) << 7;
        firstCopy |= (symbol.Get(7, 8) ? 1 : 0) << 8;
        for (int i = 9; i < 15; i++)
        {
            firstCopy |= (symbol.Get(14 - i, 8) ? 1 : 0) << i;
        }

        var secondCopy = 0;
        for (int i = 0; i < 8; i++)
        {
            secondCopy |= (symbol.Get(size - 1 - i, 8) ? 1 : 0) << i;
        }

        for (int i = 8; i < 15; i++)
        {
            secondCopy |= (symbol.Get(8, size - 15 + i) ? 1 : 0) << i;
        }

        if (firstCopy != secondCopy || !symbol.Get(8, size - 8))
        {
            return null;
        }

        int[] reference = FormatWordsFromReference();
        int formatData = Array.IndexOf(reference, firstCopy);
        if (formatData < 0)
        {
            return null;
        }

        int levelBits = formatData >> 3;
        int mask = formatData & 7;
        QrLevel level = levelBits switch { 1 => QrLevel.L, 0 => QrLevel.M, 3 => QrLevel.Q, _ => QrLevel.H };

        bool[,] function = FunctionMap(version);
        var bits = new List<bool>();
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (int vertical = 0; vertical < size; vertical++)
            {
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? size - 1 - vertical : vertical;
                    if (!function[x, y])
                    {
                        bool value = symbol.Get(x, y);
                        if (Mask(mask, x, y))
                        {
                            value = !value;
                        }

                        bits.Add(value);
                    }
                }
            }
        }

        int rawCodewords = QrTables.RawCodewords(version);
        if (bits.Count < rawCodewords * 8)
        {
            return null;
        }

        var codewords = new byte[rawCodewords];
        for (int i = 0; i < rawCodewords * 8; i++)
        {
            if (bits[i])
            {
                codewords[i >> 3] |= (byte)(0x80 >> (i & 7));
            }
        }

        int blockCount = QrTables.BlockCount(level, version);
        int eccLength = QrTables.EccPerBlock(level, version);
        int shortBlocks = blockCount - rawCodewords % blockCount;
        int shortLength = rawCodewords / blockCount;
        var blocks = new List<byte>[blockCount];
        for (int b = 0; b < blockCount; b++)
        {
            blocks[b] = new List<byte>();
        }

        int cursor = 0;
        for (int column = 0; column <= shortLength; column++)
        {
            for (int b = 0; b < blockCount; b++)
            {
                if (column == shortLength - eccLength && b < shortBlocks)
                {
                    continue;
                }

                if (cursor < codewords.Length)
                {
                    blocks[b].Add(codewords[cursor++]);
                }
            }
        }

        var data = new List<byte>();
        bool syndromesZero = true;
        for (int b = 0; b < blockCount; b++)
        {
            List<byte> block = blocks[b];
            for (int root = 0; root < eccLength; root++)
            {
                int accumulator = 0;
                foreach (byte value in block)
                {
                    accumulator = GfMul(accumulator, GfExp[root]) ^ value;
                }

                if (accumulator != 0)
                {
                    syndromesZero = false;
                }
            }

            data.AddRange(block.Take(block.Count - eccLength));
        }

        return new QrReadResult
        {
            Version = version,
            Level = level,
            Mask = mask,
            FormatWord = firstCopy,
            DataCodewords = data.ToArray(),
            SyndromesZero = syndromesZero,
            Payload = DecodePayload(data.ToArray(), version) ?? string.Empty,
        };
    }

    private static string? DecodePayload(byte[] data, int version)
    {
        int position = 0;
        int totalBits = data.Length * 8;
        int Take(int count)
        {
            int value = 0;
            for (int i = 0; i < count; i++)
            {
                int bit = position < totalBits ? (data[position >> 3] >> (7 - (position & 7))) & 1 : 0;
                value = (value << 1) | bit;
                position++;
            }

            return value;
        }

        int group = version <= 9 ? 0 : version <= 26 ? 1 : 2;
        var bytes = new List<byte>();
        var text = new StringBuilder();
        while (totalBits - position >= 4)
        {
            int mode = Take(4);
            if (mode == 0)
            {
                break;
            }

            if (mode == 1)
            {
                int count = Take(10 + 2 * group);
                while (count > 0)
                {
                    int take = Math.Min(3, count);
                    text.Append(Take(take * 3 + 1).ToString("D" + take));
                    count -= take;
                }
            }
            else if (mode == 2)
            {
                int count = Take(9 + 2 * group);
                while (count > 1)
                {
                    int pair = Take(11);
                    text.Append(QrSegment.AlphanumericCharset[pair / 45]).Append(QrSegment.AlphanumericCharset[pair % 45]);
                    count -= 2;
                }

                if (count == 1)
                {
                    text.Append(QrSegment.AlphanumericCharset[Take(6)]);
                }
            }
            else if (mode == 8)
            {
                int count = Take(8 + 2 * group);
                var kanjiBytes = new List<byte>();
                for (int i = 0; i < count; i++)
                {
                    int packed = Take(13);
                    int value = (packed / 0xC0) << 8 | (packed % 0xC0);
                    value += value + 0x8140 > 0x9FFC ? 0xC140 : 0x8140;
                    kanjiBytes.Add((byte)(value >> 8));
                    kanjiBytes.Add((byte)(value & 0xFF));
                }

                text.Append(Encoding.GetEncoding(932).GetString(kanjiBytes.ToArray()));
            }
            else if (mode == 4)
            {
                int count = Take(group == 0 ? 8 : 16);
                var segmentBytes = new byte[count];
                for (int i = 0; i < count; i++)
                {
                    segmentBytes[i] = (byte)Take(8);
                }

                text.Append(Encoding.UTF8.GetString(segmentBytes));
            }
            else
            {
                return null;
            }
        }

        return text.ToString();
    }
}
