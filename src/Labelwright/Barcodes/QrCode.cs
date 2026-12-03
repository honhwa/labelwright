#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Labelwright.Barcodes;

internal static class QrCode
{
    public static MatrixSymbol EncodeZpl(string fieldData, int model)
    {
        string text = BarcodeLimits.ClampInput(fieldData);
        QrLevel level = QrLevel.Q;
        bool manual = false;
        string payload = text;

        if (text.Length >= 3 && text[2] == ',' && TryParseLevel(text[0], out QrLevel parsedLevel) && IsInputModeCharacter(text[1]))
        {
            level = parsedLevel;
            manual = char.ToUpperInvariant(text[1]) == 'M';
            payload = text.Substring(3);
        }

        if (payload.Length == 0)
        {
            return new MatrixSymbol();
        }

        List<QrSegment> segments = manual ? ParseManual(payload) : new List<QrSegment> { QrSegment.Auto(payload) };
        return QrEncoder.Encode(segments, level);
    }

    private static bool TryParseLevel(char character, out QrLevel level)
    {
        switch (char.ToUpperInvariant(character))
        {
            case 'H':
                level = QrLevel.H;
                return true;
            case 'Q':
                level = QrLevel.Q;
                return true;
            case 'M':
                level = QrLevel.M;
                return true;
            case 'L':
                level = QrLevel.L;
                return true;
            default:
                level = QrLevel.Q;
                return false;
        }
    }

    private static bool IsInputModeCharacter(char character)
    {
        char upper = char.ToUpperInvariant(character);
        return upper == 'A' || upper == 'M';
    }

    private static List<QrSegment> ParseManual(string payload)
    {
        var segments = new List<QrSegment>();
        int position = 0;
        while (position < payload.Length)
        {
            char modeCharacter = char.ToUpperInvariant(payload[position]);
            if (modeCharacter == 'N')
            {
                position++;
                int start = position;
                while (position < payload.Length && payload[position] >= '0' && payload[position] <= '9')
                {
                    position++;
                }

                if (position == start)
                {
                    AddAutomaticRemainder(segments, payload, position);
                    break;
                }

                segments.Add(QrSegment.Numeric(payload.Substring(start, position - start)));
            }
            else if (modeCharacter == 'A')
            {
                AddAutomaticRemainder(segments, payload, position + 1);
                break;
            }
            else if (modeCharacter == 'B' || modeCharacter == 'K')
            {
                position++;
                if (modeCharacter == 'K')
                {
                    QrSegment? kanji = QrSegment.Kanji(payload.Substring(position));
                    if (kanji != null)
                    {
                        segments.Add(kanji);
                        break;
                    }
                }

                int limit = int.MaxValue;
                if (modeCharacter == 'B' && position + 4 <= payload.Length && AllDigits(payload, position, 4))
                {
                    limit = int.Parse(payload.AsSpan(position, 4), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture);
                    position += 4;
                }

                var bytes = new List<byte>();
                var buffer = new byte[4];
                while (position < payload.Length)
                {
                    int runeLength = char.IsHighSurrogate(payload[position]) && position + 1 < payload.Length && char.IsLowSurrogate(payload[position + 1]) ? 2 : 1;
                    int written = Encoding.UTF8.GetBytes(payload.AsSpan(position, runeLength), buffer);
                    if (bytes.Count + written > limit)
                    {
                        break;
                    }

                    for (int i = 0; i < written; i++)
                    {
                        bytes.Add(buffer[i]);
                    }

                    position += runeLength;
                }

                if (bytes.Count > 0)
                {
                    segments.Add(QrSegment.Bytes(bytes.ToArray()));
                }
                else if (limit == 0)
                {
                    continue;
                }
                else
                {
                    break;
                }
            }
            else
            {
                if (segments.Count == 0)
                {
                    AddAutomaticRemainder(segments, payload, position);
                }

                break;
            }
        }

        return segments;
    }

    private static void AddAutomaticRemainder(List<QrSegment> segments, string payload, int position)
    {
        if (position < payload.Length)
        {
            segments.Add(QrSegment.Auto(payload.Substring(position)));
        }
    }

    private static bool AllDigits(string text, int start, int length)
    {
        for (int i = start; i < start + length; i++)
        {
            if (text[i] < '0' || text[i] > '9')
            {
                return false;
            }
        }

        return true;
    }
}
