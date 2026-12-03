#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal sealed class AztecOptions
{
    public int ErrorControl;
}

internal static class Aztec
{
    private const int Upper = 0;
    private const int Lower = 1;
    private const int Mixed = 2;
    private const int Punct = 3;
    private const int Digit = 4;

    private static readonly int[] WordSizes =
    {
        4, 6, 6, 8, 8, 8, 8, 8, 8, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10, 10,
        12, 12, 12, 12, 12, 12, 12, 12, 12, 12,
    };

    private static readonly Dictionary<int, GaloisFieldRs.Field> Fields = new Dictionary<int, GaloisFieldRs.Field>
    {
        { 4, new GaloisFieldRs.Field(0x13, 16) },
        { 6, new GaloisFieldRs.Field(0x43, 64) },
        { 8, new GaloisFieldRs.Field(0x12D, 256) },
        { 10, new GaloisFieldRs.Field(0x409, 1024) },
        { 12, new GaloisFieldRs.Field(0x1069, 4096) },
    };

    private const string UpperChars = " ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string LowerChars = " abcdefghijklmnopqrstuvwxyz";
    private static readonly int[] MixedChars =
    {
        -1, ' ', 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 27, 28, 29, 30, 31, '@', '\\', '^', '_', '`', '|', '~', 127, -1, -1, -1, -1,
    };

    private static readonly int[] PunctChars =
    {
        -1, 13, -1, -1, -1, -1, '!', '"', '#', '$', '%', '&', '\'', '(', ')', '*', '+', ',', '-', '.', '/', ':', ';', '<', '=', '>', '?', '[', ']', '{', '}', -1,
    };

    public static RectMatrixSymbol Encode(string fieldData, AztecOptions options)
    {
        string text = BarcodeLimits.ClampInput(fieldData);
        if (text.Length == 0)
        {
            return RectMatrixSymbol.Empty();
        }

        byte[] bytes = ToBytes(text);
        var bits = HighLevelEncode(bytes);
        return BuildSymbol(bits, options.ErrorControl);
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

    private static int CodeIn(int mode, int value)
    {
        switch (mode)
        {
            case Upper:
                return value >= 'A' && value <= 'Z' ? value - 'A' + 2 : value == ' ' ? 1 : -1;
            case Lower:
                return value >= 'a' && value <= 'z' ? value - 'a' + 2 : value == ' ' ? 1 : -1;
            case Mixed:
                return Array.IndexOf(MixedChars, value, 1, 27);
            case Punct:
                return value == 13 ? 1 : Array.IndexOf(PunctChars, value, 6, 25);
            default:
                return value >= '0' && value <= '9' ? value - '0' + 2 : value == ' ' ? 1 : value == ',' ? 12 : value == '.' ? 13 : -1;
        }
    }

    private static int CodeBits(int mode)
    {
        return mode == Digit ? 4 : 5;
    }

    private static void Append(List<bool> bits, int value, int count)
    {
        for (int i = count - 1; i >= 0; i--)
        {
            bits.Add(((value >> i) & 1) != 0);
        }
    }

    private static void Latch(List<bool> bits, int from, int to)
    {
        if (from == to)
        {
            return;
        }

        switch (from)
        {
            case Upper:
                if (to == Lower)
                {
                    Append(bits, 28, 5);
                }
                else if (to == Mixed)
                {
                    Append(bits, 29, 5);
                }
                else if (to == Digit)
                {
                    Append(bits, 30, 5);
                }
                else
                {
                    Append(bits, 29, 5);
                    Append(bits, 30, 5);
                }

                break;
            case Lower:
                if (to == Upper)
                {
                    Append(bits, 30, 5);
                    Append(bits, 14, 4);
                }
                else if (to == Mixed)
                {
                    Append(bits, 29, 5);
                }
                else if (to == Digit)
                {
                    Append(bits, 30, 5);
                }
                else
                {
                    Append(bits, 29, 5);
                    Append(bits, 30, 5);
                }

                break;
            case Mixed:
                if (to == Upper)
                {
                    Append(bits, 29, 5);
                }
                else if (to == Lower)
                {
                    Append(bits, 28, 5);
                }
                else if (to == Punct)
                {
                    Append(bits, 30, 5);
                }
                else
                {
                    Append(bits, 29, 5);
                    Append(bits, 30, 5);
                }

                break;
            case Punct:
                Append(bits, 31, 5);
                if (to != Upper)
                {
                    Latch(bits, Upper, to);
                }

                break;
            default:
                Append(bits, 14, 4);
                if (to != Upper)
                {
                    Latch(bits, Upper, to);
                }

                break;
        }
    }

    private static List<bool> HighLevelEncode(byte[] data)
    {
        var bits = new List<bool>();
        int mode = Upper;
        int index = 0;
        while (index < data.Length)
        {
            int value = data[index];
            int target = FindMode(value, mode);
            if (target >= 0)
            {
                if (target != mode && target == Punct && mode != Punct)
                {
                    bool nextAlsoPunct = index + 1 < data.Length && CodeIn(Punct, data[index + 1]) >= 0 && CodeIn(mode, data[index + 1]) < 0;
                    if (!nextAlsoPunct)
                    {
                        Append(bits, 0, CodeBits(mode));
                        Append(bits, CodeIn(Punct, value), 5);
                        index++;
                        continue;
                    }
                }

                Latch(bits, mode, target);
                mode = target;
                Append(bits, CodeIn(mode, value), CodeBits(mode));
                index++;
                continue;
            }

            int run = 0;
            while (index + run < data.Length && FindMode(data[index + run], mode) < 0)
            {
                run++;
            }

            if (mode == Punct || mode == Digit)
            {
                Latch(bits, mode, Upper);
                mode = Upper;
            }

            Append(bits, 31, 5);
            if (run <= 31)
            {
                Append(bits, run, 5);
            }
            else
            {
                Append(bits, 0, 5);
                Append(bits, run - 31, 11);
            }

            for (int i = 0; i < run; i++)
            {
                Append(bits, data[index + i], 8);
            }

            index += run;
        }

        return bits;
    }

    private static int FindMode(int value, int current)
    {
        if (CodeIn(current, value) >= 0)
        {
            return current;
        }

        int[] order = { Upper, Lower, Digit, Mixed, Punct };
        foreach (int candidate in order)
        {
            if (candidate != current && CodeIn(candidate, value) >= 0)
            {
                return candidate;
            }
        }

        return -1;
    }

    private static List<bool> StuffBits(List<bool> bits, int wordSize)
    {
        var output = new List<bool>(bits.Count + bits.Count / wordSize + wordSize);
        int mask = (1 << wordSize) - 2;
        for (int i = 0; i < bits.Count; i += wordSize)
        {
            int word = 0;
            for (int j = 0; j < wordSize; j++)
            {
                if (i + j >= bits.Count || bits[i + j])
                {
                    word |= 1 << (wordSize - 1 - j);
                }
            }

            if ((word & mask) == mask)
            {
                Append(output, word & mask, wordSize);
                i--;
            }
            else if ((word & mask) == 0)
            {
                Append(output, word | 1, wordSize);
                i--;
            }
            else
            {
                Append(output, word, wordSize);
            }
        }

        return output;
    }

    private static int TotalBitsInLayer(int layers, bool compact)
    {
        return ((compact ? 88 : 112) + 16 * layers) * layers;
    }

    private static List<bool> GenerateCheckWords(List<bool> bits, int totalBits, int wordSize)
    {
        int messageWords = bits.Count / wordSize;
        int totalWords = totalBits / wordSize;
        var words = new int[totalWords];
        for (int i = 0; i < messageWords; i++)
        {
            int value = 0;
            for (int j = 0; j < wordSize; j++)
            {
                value = (value << 1) | (bits[i * wordSize + j] ? 1 : 0);
            }

            words[i] = value;
        }

        GaloisFieldRs.Field field = Fields[wordSize];
        int eccWords = totalWords - messageWords;
        int[] generator = field.Generator(eccWords, 1);
        int[] remainder = field.Remainder(words, messageWords, generator);
        for (int i = 0; i < eccWords; i++)
        {
            words[messageWords + i] = remainder[i];
        }

        var result = new List<bool>();
        Append(result, 0, totalBits % wordSize);
        foreach (int word in words)
        {
            Append(result, word, wordSize);
        }

        return result;
    }

    private static RectMatrixSymbol BuildSymbol(List<bool> data, int errorControl)
    {
        int percent = 23;
        int forcedLayers = 0;
        bool forcedCompact = false;
        if (errorControl >= 1 && errorControl <= 99)
        {
            percent = errorControl;
        }
        else if (errorControl >= 101 && errorControl <= 104)
        {
            forcedLayers = errorControl - 100;
            forcedCompact = true;
        }
        else if (errorControl >= 201 && errorControl <= 232)
        {
            forcedLayers = errorControl - 200;
        }

        bool compact = false;
        int layers = 0;
        int wordSize = 0;
        List<bool>? stuffed = null;
        for (int candidate = 0; candidate <= 36; candidate++)
        {
            bool candidateCompact = candidate <= 3;
            int candidateLayers = candidateCompact ? candidate + 1 : candidate - 3;
            if (forcedLayers > 0 && (candidateCompact != forcedCompact || candidateLayers != forcedLayers))
            {
                continue;
            }

            if (candidateLayers > 32)
            {
                break;
            }

            int totalBits = TotalBitsInLayer(candidateLayers, candidateCompact);
            int candidateWordSize = WordSizes[candidateLayers];
            List<bool> candidateStuffed = StuffBits(data, candidateWordSize);
            int messageWords = candidateStuffed.Count / candidateWordSize;
            int totalWords = totalBits / candidateWordSize;
            int eccWords = totalWords - messageWords;
            int requiredEcc = (totalWords * percent + 99) / 100 + 3;
            if (eccWords < (forcedLayers > 0 ? 3 : requiredEcc))
            {
                continue;
            }

            if (candidateCompact && messageWords > 64)
            {
                continue;
            }

            compact = candidateCompact;
            layers = candidateLayers;
            wordSize = candidateWordSize;
            stuffed = candidateStuffed;
            break;
        }

        if (stuffed == null)
        {
            return RectMatrixSymbol.Empty();
        }

        int symbolTotalBits = TotalBitsInLayer(layers, compact);
        int messageSizeInWords = stuffed.Count / wordSize;
        List<bool> messageBits = GenerateCheckWords(stuffed, symbolTotalBits, wordSize);

        var modeMessage = new List<bool>();
        if (compact)
        {
            Append(modeMessage, layers - 1, 2);
            Append(modeMessage, messageSizeInWords - 1, 6);
            modeMessage = GenerateCheckWords(modeMessage, 28, 4);
        }
        else
        {
            Append(modeMessage, layers - 1, 5);
            Append(modeMessage, messageSizeInWords - 1, 11);
            modeMessage = GenerateCheckWords(modeMessage, 40, 4);
        }

        int baseMatrixSize = (compact ? 11 : 14) + layers * 4;
        var alignmentMap = new int[baseMatrixSize];
        int matrixSize;
        if (compact)
        {
            matrixSize = baseMatrixSize;
            for (int i = 0; i < alignmentMap.Length; i++)
            {
                alignmentMap[i] = i;
            }
        }
        else
        {
            matrixSize = baseMatrixSize + 1 + 2 * ((baseMatrixSize / 2 - 1) / 15);
            int origCenter = baseMatrixSize / 2;
            int center = matrixSize / 2;
            for (int i = 0; i < origCenter; i++)
            {
                int newOffset = i + i / 15;
                alignmentMap[origCenter - i - 1] = center - newOffset - 1;
                alignmentMap[origCenter + i] = center + newOffset + 1;
            }
        }

        var modules = new bool[matrixSize * matrixSize];
        void Set(int x, int y)
        {
            modules[y * matrixSize + x] = true;
        }

        int rowOffset = 0;
        for (int i = 0; i < layers; i++)
        {
            int rowSize = (layers - i) * 4 + (compact ? 9 : 12);
            for (int j = 0; j < rowSize; j++)
            {
                int columnOffset = j * 2;
                for (int k = 0; k < 2; k++)
                {
                    if (messageBits[rowOffset + columnOffset + k])
                    {
                        Set(alignmentMap[i * 2 + k], alignmentMap[i * 2 + j]);
                    }

                    if (messageBits[rowOffset + rowSize * 2 + columnOffset + k])
                    {
                        Set(alignmentMap[i * 2 + j], alignmentMap[baseMatrixSize - 1 - i * 2 - k]);
                    }

                    if (messageBits[rowOffset + rowSize * 4 + columnOffset + k])
                    {
                        Set(alignmentMap[baseMatrixSize - 1 - i * 2 - k], alignmentMap[baseMatrixSize - 1 - i * 2 - j]);
                    }

                    if (messageBits[rowOffset + rowSize * 6 + columnOffset + k])
                    {
                        Set(alignmentMap[baseMatrixSize - 1 - i * 2 - j], alignmentMap[i * 2 + k]);
                    }
                }
            }

            rowOffset += rowSize * 8;
        }

        int middle = matrixSize / 2;
        if (compact)
        {
            for (int i = 0; i < 7; i++)
            {
                int offset = middle - 3 + i;
                if (modeMessage[i])
                {
                    Set(offset, middle - 5);
                }

                if (modeMessage[i + 7])
                {
                    Set(middle + 5, offset);
                }

                if (modeMessage[20 - i])
                {
                    Set(offset, middle + 5);
                }

                if (modeMessage[27 - i])
                {
                    Set(middle - 5, offset);
                }
            }
        }
        else
        {
            for (int i = 0; i < 10; i++)
            {
                int offset = middle - 5 + i + i / 5;
                if (modeMessage[i])
                {
                    Set(offset, middle - 7);
                }

                if (modeMessage[i + 10])
                {
                    Set(middle + 7, offset);
                }

                if (modeMessage[29 - i])
                {
                    Set(offset, middle + 7);
                }

                if (modeMessage[39 - i])
                {
                    Set(middle - 7, offset);
                }
            }
        }

        int bullseye = compact ? 5 : 7;
        for (int i = 0; i < bullseye; i += 2)
        {
            for (int j = middle - i; j <= middle + i; j++)
            {
                Set(j, middle - i);
                Set(j, middle + i);
                Set(middle - i, j);
                Set(middle + i, j);
            }
        }

        Set(middle - bullseye, middle - bullseye);
        Set(middle - bullseye + 1, middle - bullseye);
        Set(middle - bullseye, middle - bullseye + 1);
        Set(middle + bullseye, middle - bullseye);
        Set(middle + bullseye, middle - bullseye + 1);
        Set(middle + bullseye, middle + bullseye - 1);

        if (!compact)
        {
            for (int i = 0, j = 0; i < baseMatrixSize / 2 - 1; i += 15, j += 16)
            {
                for (int k = middle & 1; k < matrixSize; k += 2)
                {
                    Set(middle - j, k);
                    Set(middle + j, k);
                    Set(k, middle - j);
                    Set(k, middle + j);
                }
            }
        }

        return new RectMatrixSymbol(matrixSize, matrixSize, modules);
    }
}
