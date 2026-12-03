#nullable enable
using System;
using System.Collections.Generic;

namespace Labelwright.Barcodes;

internal static class QrEncoder
{
    public static int ChooseVersion(IReadOnlyList<QrSegment> segments, QrLevel level)
    {
        for (int version = QrTables.MinVersion; version <= QrTables.MaxVersion; version++)
        {
            long bits = 0;
            foreach (QrSegment segment in segments)
            {
                bits += 4 + QrTables.CountBits(segment.Mode, version) + segment.Bits.Count;
            }

            if (bits <= (long)QrTables.DataCodewords(level, version) * 8)
            {
                return version;
            }
        }

        return 0;
    }

    public static byte[] BuildDataCodewords(IReadOnlyList<QrSegment> segments, int version, QrLevel level)
    {
        var bits = new BitList();
        foreach (QrSegment segment in segments)
        {
            bits.Append(QrTables.ModeIndicator(segment.Mode), 4);
            bits.Append(segment.CharacterCount, QrTables.CountBits(segment.Mode, version));
            bits.AppendAll(segment.Bits);
        }

        int capacityBits = QrTables.DataCodewords(level, version) * 8;
        bits.Append(0, Math.Min(4, capacityBits - bits.Count));
        bits.Append(0, (8 - bits.Count % 8) % 8);
        var data = new byte[capacityBits / 8];
        for (int i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                data[i >> 3] |= (byte)(0x80 >> (i & 7));
            }
        }

        byte pad = 0xEC;
        for (int i = bits.Count / 8; i < data.Length; i++)
        {
            data[i] = pad;
            pad = pad == 0xEC ? (byte)0x11 : (byte)0xEC;
        }

        return data;
    }

    public static byte[] AddEccAndInterleave(byte[] data, int version, QrLevel level)
    {
        int blockCount = QrTables.BlockCount(level, version);
        int eccLength = QrTables.EccPerBlock(level, version);
        int rawCodewords = QrTables.RawCodewords(version);
        int shortBlockCount = blockCount - rawCodewords % blockCount;
        int shortBlockLength = rawCodewords / blockCount;
        byte[] generator = ReedSolomon.Generator(eccLength);

        var blocks = new byte[blockCount][];
        int offset = 0;
        for (int i = 0; i < blockCount; i++)
        {
            int dataLength = shortBlockLength - eccLength + (i < shortBlockCount ? 0 : 1);
            var block = new byte[dataLength];
            Array.Copy(data, offset, block, 0, dataLength);
            offset += dataLength;
            byte[] ecc = ReedSolomon.Remainder(block, generator);
            var full = new byte[shortBlockLength + 1];
            Array.Copy(block, full, dataLength);
            Array.Copy(ecc, 0, full, shortBlockLength + 1 - eccLength, eccLength);
            blocks[i] = full;
        }

        var result = new byte[rawCodewords];
        int written = 0;
        for (int column = 0; column <= shortBlockLength; column++)
        {
            for (int block = 0; block < blockCount; block++)
            {
                if (column != shortBlockLength - eccLength || block >= shortBlockCount)
                {
                    result[written++] = blocks[block][column];
                }
            }
        }

        return result;
    }

    public static MatrixSymbol Encode(IReadOnlyList<QrSegment> segments, QrLevel level)
    {
        if (segments.Count == 0)
        {
            return new MatrixSymbol();
        }

        int version = ChooseVersion(segments, level);
        if (version == 0)
        {
            return new MatrixSymbol();
        }

        byte[] data = BuildDataCodewords(segments, version, level);
        byte[] codewords = AddEccAndInterleave(data, version, level);
        var builder = new MatrixBuilder(version, level);
        return builder.Build(codewords);
    }

    private sealed class MatrixBuilder
    {
        private readonly int version;
        private readonly QrLevel level;
        private readonly int size;
        private readonly bool[] modules;
        private readonly bool[] reserved;

        public MatrixBuilder(int version, QrLevel level)
        {
            this.version = version;
            this.level = level;
            size = QrTables.Size(version);
            modules = new bool[size * size];
            reserved = new bool[size * size];
        }

        public MatrixSymbol Build(byte[] codewords)
        {
            DrawFunctionPatterns();
            PlaceCodewords(codewords);

            int bestMask = 0;
            int bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                ApplyMask(mask);
                DrawFormatBits(mask);
                int penalty = Penalty();
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestMask = mask;
                }

                ApplyMask(mask);
            }

            ApplyMask(bestMask);
            DrawFormatBits(bestMask);
            return new MatrixSymbol(size, modules);
        }

        private void SetFunction(int x, int y, bool dark)
        {
            modules[y * size + x] = dark;
            reserved[y * size + x] = true;
        }

        private void DrawFunctionPatterns()
        {
            for (int i = 0; i < size; i++)
            {
                SetFunction(6, i, i % 2 == 0);
                SetFunction(i, 6, i % 2 == 0);
            }

            DrawFinder(3, 3);
            DrawFinder(size - 4, 3);
            DrawFinder(3, size - 4);

            int[] positions = QrTables.AlignmentPositions(version);
            int count = positions.Length;
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    bool cornerOverlap = (i == 0 && j == 0) || (i == 0 && j == count - 1) || (i == count - 1 && j == 0);
                    if (!cornerOverlap)
                    {
                        DrawAlignment(positions[i], positions[j]);
                    }
                }
            }

            DrawFormatBits(0);
            DrawVersionInformation();
        }

        private void DrawFinder(int centerX, int centerY)
        {
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    int x = centerX + dx;
                    int y = centerY + dy;
                    if (x >= 0 && x < size && y >= 0 && y < size)
                    {
                        SetFunction(x, y, distance != 2 && distance != 4);
                    }
                }
            }
        }

        private void DrawAlignment(int centerX, int centerY)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    SetFunction(centerX + dx, centerY + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            }
        }

        private void DrawFormatBits(int mask)
        {
            int data = (QrTables.FormatLevelBits(level) << 3) | mask;
            int remainder = data;
            for (int i = 0; i < 10; i++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
            }

            int bits = ((data << 10) | remainder) ^ 0x5412;
            for (int i = 0; i <= 5; i++)
            {
                SetFunction(8, i, Bit(bits, i));
            }

            SetFunction(8, 7, Bit(bits, 6));
            SetFunction(8, 8, Bit(bits, 7));
            SetFunction(7, 8, Bit(bits, 8));
            for (int i = 9; i < 15; i++)
            {
                SetFunction(14 - i, 8, Bit(bits, i));
            }

            for (int i = 0; i < 8; i++)
            {
                SetFunction(size - 1 - i, 8, Bit(bits, i));
            }

            for (int i = 8; i < 15; i++)
            {
                SetFunction(8, size - 15 + i, Bit(bits, i));
            }

            SetFunction(8, size - 8, true);
        }

        private void DrawVersionInformation()
        {
            if (version < 7)
            {
                return;
            }

            int remainder = version;
            for (int i = 0; i < 12; i++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
            }

            int bits = (version << 12) | remainder;
            for (int i = 0; i < 18; i++)
            {
                bool dark = Bit(bits, i);
                int a = size - 11 + i % 3;
                int b = i / 3;
                SetFunction(a, b, dark);
                SetFunction(b, a, dark);
            }
        }

        private static bool Bit(int value, int index)
        {
            return ((value >> index) & 1) != 0;
        }

        private void PlaceCodewords(byte[] codewords)
        {
            int bitIndex = 0;
            int totalBits = codewords.Length * 8;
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
                        if (!reserved[y * size + x] && bitIndex < totalBits)
                        {
                            modules[y * size + x] = Bit(codewords[bitIndex >> 3], 7 - (bitIndex & 7));
                            bitIndex++;
                        }
                    }
                }
            }
        }

        private void ApplyMask(int mask)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (reserved[y * size + x])
                    {
                        continue;
                    }

                    bool invert;
                    switch (mask)
                    {
                        case 0:
                            invert = (x + y) % 2 == 0;
                            break;
                        case 1:
                            invert = y % 2 == 0;
                            break;
                        case 2:
                            invert = x % 3 == 0;
                            break;
                        case 3:
                            invert = (x + y) % 3 == 0;
                            break;
                        case 4:
                            invert = (x / 3 + y / 2) % 2 == 0;
                            break;
                        case 5:
                            invert = x * y % 2 + x * y % 3 == 0;
                            break;
                        case 6:
                            invert = (x * y % 2 + x * y % 3) % 2 == 0;
                            break;
                        default:
                            invert = ((x + y) % 2 + x * y % 3) % 2 == 0;
                            break;
                    }

                    if (invert)
                    {
                        modules[y * size + x] = !modules[y * size + x];
                    }
                }
            }
        }

        private bool At(int line, int position, bool horizontal)
        {
            return horizontal ? modules[line * size + position] : modules[position * size + line];
        }

        private int Penalty()
        {
            int result = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                bool horizontal = pass == 0;
                for (int line = 0; line < size; line++)
                {
                    bool runColor = At(line, 0, horizontal);
                    int runLength = 1;
                    for (int position = 1; position < size; position++)
                    {
                        bool current = At(line, position, horizontal);
                        if (current == runColor)
                        {
                            runLength++;
                            continue;
                        }

                        if (runLength >= 5)
                        {
                            result += 3 + runLength - 5;
                        }

                        runColor = current;
                        runLength = 1;
                    }

                    if (runLength >= 5)
                    {
                        result += 3 + runLength - 5;
                    }

                    for (int start = 0; start + 11 <= size; start++)
                    {
                        if (MatchesFinderLike(line, start, horizontal))
                        {
                            result += 40;
                        }
                    }
                }
            }

            for (int y = 0; y < size - 1; y++)
            {
                for (int x = 0; x < size - 1; x++)
                {
                    bool color = modules[y * size + x];
                    if (color == modules[y * size + x + 1] && color == modules[(y + 1) * size + x] && color == modules[(y + 1) * size + x + 1])
                    {
                        result += 3;
                    }
                }
            }

            int dark = 0;
            foreach (bool module in modules)
            {
                if (module)
                {
                    dark++;
                }
            }

            int total = size * size;
            result += ((Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1) * 10;
            return result;
        }

        private static readonly bool[] FinderLikeForward =
            { false, false, false, false, true, false, true, true, true, false, true };

        private static readonly bool[] FinderLikeBackward =
            { true, false, true, true, true, false, true, false, false, false, false };

        private bool MatchesFinderLike(int line, int start, bool horizontal)
        {
            bool forward = true;
            bool backward = true;
            for (int i = 0; i < 11 && (forward || backward); i++)
            {
                bool value = At(line, start + i, horizontal);
                forward &= value == FinderLikeForward[i];
                backward &= value == FinderLikeBackward[i];
            }

            return forward || backward;
        }
    }
}
