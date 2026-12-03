#nullable enable
using System;
using System.Collections.Generic;

namespace Labelwright.Barcodes;

internal enum QrLevel
{
    L = 0,
    M = 1,
    Q = 2,
    H = 3,
}

internal enum QrMode
{
    Numeric,
    Alphanumeric,
    Byte,
    Kanji,
}

internal static class QrTables
{
    internal const int MinVersion = 1;
    internal const int MaxVersion = 40;

    private static readonly int[][] EccCodewordsPerBlock =
    {
        new[] { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        new[] { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
        new[] { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        new[] { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
    };

    private static readonly int[][] BlockCounts =
    {
        new[] { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
        new[] { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
        new[] { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
        new[] { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 },
    };

    public static int Size(int version)
    {
        return 17 + 4 * version;
    }

    public static int EccPerBlock(QrLevel level, int version)
    {
        return EccCodewordsPerBlock[(int)level][version];
    }

    public static int BlockCount(QrLevel level, int version)
    {
        return BlockCounts[(int)level][version];
    }

    public static int RawDataModules(int version)
    {
        int result = (16 * version + 128) * version + 64;
        if (version >= 2)
        {
            int alignmentCount = version / 7 + 2;
            result -= (25 * alignmentCount - 10) * alignmentCount - 55;
            if (version >= 7)
            {
                result -= 36;
            }
        }

        return result;
    }

    public static int RawCodewords(int version)
    {
        return RawDataModules(version) / 8;
    }

    public static int DataCodewords(QrLevel level, int version)
    {
        return RawCodewords(version) - EccPerBlock(level, version) * BlockCount(level, version);
    }

    public static int[] AlignmentPositions(int version)
    {
        if (version == 1)
        {
            return Array.Empty<int>();
        }

        int count = version / 7 + 2;
        int step = version == 32 ? 26 : (version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
        var positions = new int[count];
        positions[0] = 6;
        int position = Size(version) - 7;
        for (int i = count - 1; i >= 1; i--)
        {
            positions[i] = position;
            position -= step;
        }

        return positions;
    }

    public static int CountBits(QrMode mode, int version)
    {
        int group = version <= 9 ? 0 : version <= 26 ? 1 : 2;
        switch (mode)
        {
            case QrMode.Numeric:
                return 10 + 2 * group;
            case QrMode.Alphanumeric:
                return 9 + 2 * group;
            case QrMode.Kanji:
                return 8 + 2 * group;
            default:
                return group == 0 ? 8 : 16;
        }
    }

    public static int ModeIndicator(QrMode mode)
    {
        switch (mode)
        {
            case QrMode.Numeric:
                return 1;
            case QrMode.Alphanumeric:
                return 2;
            case QrMode.Kanji:
                return 8;
            default:
                return 4;
        }
    }

    public static int FormatLevelBits(QrLevel level)
    {
        switch (level)
        {
            case QrLevel.L:
                return 1;
            case QrLevel.M:
                return 0;
            case QrLevel.Q:
                return 3;
            default:
                return 2;
        }
    }
}

internal static class ReedSolomon
{
    private static readonly byte[] Exp = new byte[512];
    private static readonly int[] Log = new int[256];

    static ReedSolomon()
    {
        int value = 1;
        for (int i = 0; i < 255; i++)
        {
            Exp[i] = (byte)value;
            Log[value] = i;
            value <<= 1;
            if (value >= 256)
            {
                value ^= 0x11D;
            }
        }

        for (int i = 255; i < 512; i++)
        {
            Exp[i] = Exp[i - 255];
        }
    }

    public static byte Multiply(byte left, byte right)
    {
        if (left == 0 || right == 0)
        {
            return 0;
        }

        return Exp[Log[left] + Log[right]];
    }

    public static byte[] Generator(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        byte root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                result[j] = Multiply(result[j], root);
                if (j + 1 < degree)
                {
                    result[j] ^= result[j + 1];
                }
            }

            root = Multiply(root, 2);
        }

        return result;
    }

    public static byte[] Remainder(byte[] data, byte[] generator)
    {
        var result = new byte[generator.Length];
        foreach (byte value in data)
        {
            byte factor = (byte)(value ^ result[0]);
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[result.Length - 1] = 0;
            for (int i = 0; i < result.Length; i++)
            {
                result[i] ^= Multiply(generator[i], factor);
            }
        }

        return result;
    }
}

internal sealed class BitList
{
    private bool[] bits = new bool[256];

    public int Count { get; private set; }

    public bool this[int index] => bits[index];

    public void Append(int value, int length)
    {
        for (int i = length - 1; i >= 0; i--)
        {
            if (Count == bits.Length)
            {
                Array.Resize(ref bits, bits.Length * 2);
            }

            bits[Count++] = ((value >> i) & 1) != 0;
        }
    }

    public void AppendAll(BitList other)
    {
        for (int i = 0; i < other.Count; i++)
        {
            Append(other[i] ? 1 : 0, 1);
        }
    }
}

internal sealed class QrSegment
{
    internal const string AlphanumericCharset = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    public QrMode Mode { get; }

    public int CharacterCount { get; }

    public BitList Bits { get; }

    private QrSegment(QrMode mode, int characterCount, BitList bits)
    {
        Mode = mode;
        CharacterCount = characterCount;
        Bits = bits;
    }

    public static bool IsNumeric(string text)
    {
        foreach (char character in text)
        {
            if (character < '0' || character > '9')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsAlphanumeric(string text)
    {
        foreach (char character in text)
        {
            if (AlphanumericCharset.IndexOf(character) < 0)
            {
                return false;
            }
        }

        return true;
    }

    public static QrSegment Numeric(string digits)
    {
        var bits = new BitList();
        for (int i = 0; i < digits.Length; i += 3)
        {
            int take = Math.Min(3, digits.Length - i);
            bits.Append(int.Parse(digits.Substring(i, take), System.Globalization.CultureInfo.InvariantCulture), take * 3 + 1);
        }

        return new QrSegment(QrMode.Numeric, digits.Length, bits);
    }

    public static QrSegment Alphanumeric(string text)
    {
        var bits = new BitList();
        for (int i = 0; i + 1 < text.Length; i += 2)
        {
            bits.Append(AlphanumericCharset.IndexOf(text[i]) * 45 + AlphanumericCharset.IndexOf(text[i + 1]), 11);
        }

        if (text.Length % 2 == 1)
        {
            bits.Append(AlphanumericCharset.IndexOf(text[text.Length - 1]), 6);
        }

        return new QrSegment(QrMode.Alphanumeric, text.Length, bits);
    }

    public static QrSegment Bytes(byte[] data)
    {
        var bits = new BitList();
        foreach (byte value in data)
        {
            bits.Append(value, 8);
        }

        return new QrSegment(QrMode.Byte, data.Length, bits);
    }

    public static QrSegment? Kanji(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var bits = new BitList();
        foreach (char character in text)
        {
            if (!QrKanjiTable.TryGetShiftJis(character, out int value))
            {
                return null;
            }

            if (value >= 0x8140 && value <= 0x9FFC)
            {
                value -= 0x8140;
            }
            else
            {
                value -= 0xC140;
            }

            bits.Append((value >> 8) * 0xC0 + (value & 0xFF), 13);
        }

        return new QrSegment(QrMode.Kanji, text.Length, bits);
    }

    public static QrSegment Auto(string text)
    {
        if (IsNumeric(text))
        {
            return Numeric(text);
        }

        if (IsAlphanumeric(text))
        {
            return Alphanumeric(text);
        }

        return Bytes(System.Text.Encoding.UTF8.GetBytes(text));
    }
}
