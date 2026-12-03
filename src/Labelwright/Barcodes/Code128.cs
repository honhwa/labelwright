#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class Code128
{
    private const int Fnc1 = 102;
    private const int StartBase = 103;
    private const int StopValue = 106;
    private const int SubsetA = 0;
    private const int SubsetB = 1;
    private const int SubsetC = 2;
    private const int NoItem = -1;
    private const int FncItem = -2;
    private const int InfiniteCost = int.MaxValue / 4;

    internal static readonly string[] PatternStrings =
    {
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
        "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
        "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
        "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
        "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
        "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
        "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
        "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
        "114131", "311141", "411131", "211412", "211214", "211232", "2331112",
    };

    private static readonly int[][] PatternWidths = BuildPatternWidths();

    private sealed class ValueSequence
    {
        public readonly List<int> Values = new List<int>();
        public readonly StringBuilder Text = new StringBuilder();
    }

    public static LinearSymbol EncodeZpl(string fieldData, char mode, int moduleWidth)
    {
        int width = BarcodeLimits.ClampModuleWidth(moduleWidth);
        string data = BarcodeLimits.ClampInput(fieldData);

        ValueSequence? sequence;
        switch (char.ToUpperInvariant(mode))
        {
            case 'A':
                sequence = BuildFromItems(Tokenize(data));
                break;
            case 'U':
                sequence = BuildUccCase(data);
                break;
            case 'D':
                sequence = BuildUccEan(data);
                break;
            default:
                sequence = BuildManual(data);
                break;
        }

        if (sequence == null || sequence.Values.Count < 2)
        {
            return LinearSymbol.Empty();
        }

        return Render(sequence, width);
    }

    private static int[][] BuildPatternWidths()
    {
        var result = new int[PatternStrings.Length][];
        for (int i = 0; i < PatternStrings.Length; i++)
        {
            string text = PatternStrings[i];
            result[i] = new int[text.Length];
            for (int j = 0; j < text.Length; j++)
            {
                result[i][j] = text[j] - '0';
            }
        }

        return result;
    }

    private static LinearSymbol Render(ValueSequence sequence, int moduleWidth)
    {
        long weighted = sequence.Values[0];
        for (int i = 1; i < sequence.Values.Count; i++)
        {
            weighted += (long)i * sequence.Values[i];
        }

        int check = (int)(weighted % 103);
        var runs = new List<int>(sequence.Values.Count * 6 + 14);
        foreach (int value in sequence.Values)
        {
            AppendPattern(runs, value, moduleWidth);
        }

        AppendPattern(runs, check, moduleWidth);
        AppendPattern(runs, StopValue, moduleWidth);
        return LinearSymbol.FromRuns(runs, sequence.Text.ToString());
    }

    private static void AppendPattern(List<int> runs, int value, int moduleWidth)
    {
        foreach (int width in PatternWidths[value])
        {
            runs.Add(width * moduleWidth);
        }
    }

    private static int ValueInSubset(int character, int subset)
    {
        if (subset == SubsetA)
        {
            if (character < 0 || character > 95)
            {
                return NoItem;
            }

            return character < 32 ? character + 64 : character - 32;
        }

        if (subset == SubsetB)
        {
            return character < 32 || character > 127 ? NoItem : character - 32;
        }

        return NoItem;
    }

    private static bool IsDigit(int character)
    {
        return character >= '0' && character <= '9';
    }

    private static ValueSequence? BuildManual(string data)
    {
        var sequence = new ValueSequence();
        int subset = SubsetB;
        int index = 0;
        if (data.Length >= 2 && data[0] == '>')
        {
            int start = data[1] switch { '9' => SubsetA, ':' => SubsetB, ';' => SubsetC, _ => -1 };
            if (start >= 0)
            {
                subset = start;
                index = 2;
            }
        }

        sequence.Values.Add(StartBase + subset);
        bool shiftPending = false;
        while (index < data.Length)
        {
            char current = data[index];
            if (current == '>' && index + 1 < data.Length && IsInvocation(data[index + 1]))
            {
                char code = data[index + 1];
                index += 2;
                switch (code)
                {
                    case '0':
                        AppendSingle(sequence, '>', subset, ref shiftPending);
                        break;
                    case '<':
                        AppendSingle(sequence, '^', subset, ref shiftPending);
                        break;
                    case '=':
                        AppendSingle(sequence, '~', subset, ref shiftPending);
                        break;
                    case '1':
                        if (subset != SubsetC)
                        {
                            sequence.Values.Add(95);
                        }

                        break;
                    case '2':
                        if (subset != SubsetC)
                        {
                            sequence.Values.Add(96);
                        }

                        break;
                    case '3':
                        if (subset != SubsetC)
                        {
                            sequence.Values.Add(97);
                        }

                        break;
                    case '4':
                        if (subset != SubsetC && !shiftPending)
                        {
                            sequence.Values.Add(98);
                            shiftPending = true;
                        }

                        break;
                    case '5':
                        if (subset != SubsetC)
                        {
                            sequence.Values.Add(99);
                            subset = SubsetC;
                        }

                        break;
                    case '6':
                        if (subset == SubsetB)
                        {
                            sequence.Values.Add(100);
                        }
                        else
                        {
                            sequence.Values.Add(100);
                            subset = SubsetB;
                        }

                        break;
                    case '7':
                        if (subset == SubsetA)
                        {
                            sequence.Values.Add(101);
                        }
                        else
                        {
                            sequence.Values.Add(101);
                            subset = SubsetA;
                        }

                        break;
                    case '8':
                        sequence.Values.Add(Fnc1);
                        break;
                }

                continue;
            }

            if (subset == SubsetC)
            {
                if (IsDigit(current) && index + 1 < data.Length && IsDigit(data[index + 1]))
                {
                    sequence.Values.Add((current - '0') * 10 + (data[index + 1] - '0'));
                    sequence.Text.Append(current).Append(data[index + 1]);
                    index += 2;
                }
                else if (IsDigit(current))
                {
                    sequence.Values.Add(100);
                    subset = SubsetB;
                    continue;
                }
                else
                {
                    index++;
                }

                continue;
            }

            AppendSingle(sequence, current, subset, ref shiftPending);
            index++;
        }

        return sequence;
    }

    private static bool IsInvocation(char character)
    {
        return (character >= '0' && character <= '9') || character == ':' || character == ';' || character == '<' || character == '=';
    }

    private static void AppendSingle(ValueSequence sequence, char character, int subset, ref bool shiftPending)
    {
        if (subset == SubsetC)
        {
            return;
        }

        int effective = subset;
        if (shiftPending)
        {
            effective = subset == SubsetA ? SubsetB : SubsetA;
            shiftPending = false;
        }

        int value = ValueInSubset(character, effective);
        if (value == NoItem)
        {
            return;
        }

        sequence.Values.Add(value);
        sequence.Text.Append(character);
    }

    private static List<int> Tokenize(string data)
    {
        var items = new List<int>(data.Length);
        int index = 0;
        while (index < data.Length)
        {
            char current = data[index];
            if (current == '>' && index + 1 < data.Length && IsInvocation(data[index + 1]))
            {
                char code = data[index + 1];
                index += 2;
                if (code == '8')
                {
                    items.Add(FncItem);
                }
                else if (code == '0')
                {
                    items.Add('>');
                }
                else if (code == '<')
                {
                    items.Add('^');
                }
                else if (code == '=')
                {
                    items.Add('~');
                }

                continue;
            }

            if (current <= 127)
            {
                items.Add(current);
            }

            index++;
        }

        return items;
    }

    private static ValueSequence? BuildFromItems(List<int> items)
    {
        if (items.Count == 0)
        {
            return null;
        }

        var sequence = new ValueSequence();
        EmitOptimal(items, sequence);
        return sequence;
    }

    private static bool CanEncode(List<int> items, int index, int subset, out int consumed)
    {
        consumed = 1;
        int item = items[index];
        if (item == FncItem)
        {
            return true;
        }

        if (subset == SubsetC)
        {
            if (IsDigit(item) && index + 1 < items.Count && IsDigit(items[index + 1]))
            {
                consumed = 2;
                return true;
            }

            return false;
        }

        return ValueInSubset(item, subset) != NoItem;
    }

    private static void EmitOptimal(List<int> items, ValueSequence sequence)
    {
        int count = items.Count;
        int stateCount = (count + 1) * 3;
        var cost = new int[stateCount];
        var parent = new int[stateCount];
        Array.Fill(cost, InfiniteCost);
        Array.Fill(parent, -1);
        int[] order = { SubsetB, SubsetA, SubsetC };

        for (int position = 0; position <= count; position++)
        {
            if (position == 0)
            {
                foreach (int subset in order)
                {
                    cost[subset] = 1;
                }
            }

            int[] before = { cost[position * 3], cost[position * 3 + 1], cost[position * 3 + 2] };
            foreach (int target in order)
            {
                foreach (int source in order)
                {
                    if (source == target || before[source] >= InfiniteCost)
                    {
                        continue;
                    }

                    if (before[source] + 1 < cost[position * 3 + target])
                    {
                        cost[position * 3 + target] = before[source] + 1;
                        parent[position * 3 + target] = position * 3 + source;
                    }
                }
            }

            if (position == count)
            {
                break;
            }

            foreach (int subset in order)
            {
                int node = position * 3 + subset;
                if (cost[node] >= InfiniteCost || !CanEncode(items, position, subset, out int consumed))
                {
                    continue;
                }

                int next = (position + consumed) * 3 + subset;
                if (cost[node] + 1 < cost[next])
                {
                    cost[next] = cost[node] + 1;
                    parent[next] = node;
                }
            }
        }

        int bestNode = -1;
        foreach (int subset in order)
        {
            int node = count * 3 + subset;
            if (cost[node] < InfiniteCost && (bestNode < 0 || cost[node] < cost[bestNode]))
            {
                bestNode = node;
            }
        }

        if (bestNode < 0)
        {
            return;
        }

        var path = new List<int>();
        for (int node = bestNode; node >= 0; node = parent[node])
        {
            path.Add(node);
        }

        path.Reverse();
        sequence.Values.Add(StartBase + path[0] % 3);
        for (int step = 1; step < path.Count; step++)
        {
            int fromPosition = path[step - 1] / 3;
            int toPosition = path[step] / 3;
            int toSubset = path[step] % 3;
            if (fromPosition == toPosition)
            {
                sequence.Values.Add(101 - toSubset);
                continue;
            }

            for (int index = fromPosition; index < toPosition; index++)
            {
                int item = items[index];
                if (item == FncItem)
                {
                    sequence.Values.Add(Fnc1);
                }
                else if (toSubset == SubsetC)
                {
                    sequence.Values.Add((item - '0') * 10 + (items[index + 1] - '0'));
                    sequence.Text.Append((char)item).Append((char)items[index + 1]);
                    index++;
                }
                else
                {
                    sequence.Values.Add(ValueInSubset(item, toSubset));
                    sequence.Text.Append((char)item);
                }
            }
        }
    }

    private static ValueSequence? BuildUccCase(string data)
    {
        var digits = new StringBuilder();
        foreach (char character in data)
        {
            if (IsDigit(character) && digits.Length < 19)
            {
                digits.Append(character);
            }
        }

        if (digits.Length == 0)
        {
            return null;
        }

        while (digits.Length < 19)
        {
            digits.Append('0');
        }

        digits.Append(Mod10CheckDigit(digits.ToString()));
        var sequence = new ValueSequence();
        sequence.Values.Add(StartBase + SubsetC);
        sequence.Values.Add(Fnc1);
        for (int i = 0; i < digits.Length; i += 2)
        {
            sequence.Values.Add((digits[i] - '0') * 10 + (digits[i + 1] - '0'));
        }

        sequence.Text.Append(digits);
        return sequence;
    }

    internal static char Mod10CheckDigit(string digits)
    {
        int sum = 0;
        bool tripled = true;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            sum += (digits[i] - '0') * (tripled ? 3 : 1);
            tripled = !tripled;
        }

        return (char)('0' + (10 - sum % 10) % 10);
    }

    private static int FixedDataLength(string applicationIdentifier)
    {
        switch (applicationIdentifier)
        {
            case "00":
                return 18;
            case "01":
            case "02":
            case "03":
                return 14;
            case "04":
                return 16;
            case "11":
            case "12":
            case "13":
            case "14":
            case "15":
            case "16":
            case "17":
            case "18":
            case "19":
                return 6;
            case "20":
                return 2;
            case "410":
            case "411":
            case "412":
            case "413":
            case "414":
            case "415":
            case "416":
            case "417":
            case "7001":
                return 13;
            case "7003":
                return 10;
            case "8001":
                return 14;
            case "8005":
                return 6;
            case "8006":
            case "8018":
                return 18;
        }

        if (applicationIdentifier.Length == 4 && applicationIdentifier[0] == '3' && applicationIdentifier[1] >= '1' && applicationIdentifier[1] <= '6')
        {
            return 6;
        }

        return -1;
    }

    private static bool CarriesCheckDigit(string applicationIdentifier)
    {
        switch (applicationIdentifier)
        {
            case "00":
            case "01":
            case "02":
            case "410":
            case "411":
            case "412":
            case "413":
            case "414":
            case "415":
            case "416":
            case "417":
            case "8006":
            case "8018":
                return true;
            default:
                return false;
        }
    }

    private static ValueSequence? BuildUccEan(string data)
    {
        var items = new List<int> { FncItem };
        var text = new StringBuilder();
        int index = 0;
        bool previousVariable = false;
        bool anyApplicationIdentifier = false;
        while (index < data.Length)
        {
            char current = data[index];
            if (current == '(')
            {
                int close = data.IndexOf(')', index + 1);
                if (close < 0)
                {
                    index++;
                    continue;
                }

                var identifier = new StringBuilder();
                for (int i = index + 1; i < close; i++)
                {
                    if (IsDigit(data[i]))
                    {
                        identifier.Append(data[i]);
                    }
                }

                int next = data.IndexOf('(', close + 1);
                int fieldEnd = next < 0 ? data.Length : next;
                var field = new StringBuilder();
                for (int i = close + 1; i < fieldEnd; i++)
                {
                    if (data[i] != ' ' && data[i] != ')' && data[i] >= 32 && data[i] <= 127)
                    {
                        field.Append(data[i]);
                    }
                }

                string identifierText = identifier.ToString();
                int fixedLength = FixedDataLength(identifierText);
                if (CarriesCheckDigit(identifierText) && fixedLength > 0 && field.Length == fixedLength - 1 && IsAllDigits(field.ToString()))
                {
                    field.Append(Mod10CheckDigit(field.ToString()));
                }

                if (anyApplicationIdentifier && previousVariable)
                {
                    items.Add(FncItem);
                }

                previousVariable = fixedLength < 0;
                anyApplicationIdentifier = true;
                text.Append('(').Append(identifierText).Append(')').Append(field);
                foreach (char digit in identifierText)
                {
                    items.Add(digit);
                }

                foreach (char character in field.ToString())
                {
                    items.Add(character);
                }

                index = fieldEnd;
                continue;
            }

            if (current != ' ' && current != ')' && current <= 127 && current >= 32)
            {
                items.Add(current);
                text.Append(current);
            }

            index++;
        }

        if (items.Count < 2)
        {
            return null;
        }

        var sequence = new ValueSequence();
        EmitOptimal(items, sequence);
        sequence.Text.Clear().Append(text);
        return sequence;
    }

    private static bool IsAllDigits(string text)
    {
        foreach (char character in text)
        {
            if (!IsDigit(character))
            {
                return false;
            }
        }

        return text.Length > 0;
    }
}
