using System;
using System.Text;

namespace Labelwright.Text.Encodings;

internal static class UnicodeDecoders
{
    private const char Replacement = '�';

    public static string DecodeUtf8(ReadOnlySpan<byte> data)
    {
        var builder = new StringBuilder(data.Length);
        var i = 0;
        while (i < data.Length)
        {
            var lead = data[i];
            if (lead < 0x80)
            {
                builder.Append((char)lead);
                i++;
                continue;
            }

            var continuation = 0;
            var minimum = 0;
            var codePoint = 0;
            if (lead >= 0xC2 && lead <= 0xDF)
            {
                continuation = 1;
                minimum = 0x80;
                codePoint = lead & 0x1F;
            }
            else if (lead >= 0xE0 && lead <= 0xEF)
            {
                continuation = 2;
                minimum = 0x800;
                codePoint = lead & 0x0F;
            }
            else if (lead >= 0xF0 && lead <= 0xF4)
            {
                continuation = 3;
                minimum = 0x10000;
                codePoint = lead & 0x07;
            }
            else
            {
                builder.Append(Replacement);
                i++;
                continue;
            }

            var consumed = 1;
            var valid = true;
            while (consumed <= continuation)
            {
                if (i + consumed >= data.Length || (data[i + consumed] & 0xC0) != 0x80)
                {
                    valid = false;
                    break;
                }

                codePoint = (codePoint << 6) | (data[i + consumed] & 0x3F);
                consumed++;
            }

            if (valid && (codePoint < minimum || codePoint > 0x10FFFF || (codePoint >= 0xD800 && codePoint <= 0xDFFF)))
            {
                valid = false;
            }

            if (!valid)
            {
                builder.Append(Replacement);
                i += consumed;
                continue;
            }

            AppendCodePoint(builder, codePoint);
            i += consumed;
        }

        return builder.ToString();
    }

    public static string DecodeUtf16(ReadOnlySpan<byte> data, bool bigEndian)
    {
        var builder = new StringBuilder(data.Length / 2 + 1);
        var unitCount = data.Length / 2;
        var index = 0;
        while (index < unitCount)
        {
            var unit = ReadUnit(data, index, bigEndian);
            index++;
            if (unit >= 0xD800 && unit <= 0xDBFF)
            {
                if (index < unitCount)
                {
                    var next = ReadUnit(data, index, bigEndian);
                    if (next >= 0xDC00 && next <= 0xDFFF)
                    {
                        builder.Append(unit).Append(next);
                        index++;
                        continue;
                    }
                }

                builder.Append(Replacement);
                continue;
            }

            builder.Append(unit >= 0xDC00 && unit <= 0xDFFF ? Replacement : unit);
        }

        if ((data.Length & 1) != 0)
        {
            builder.Append(Replacement);
        }

        return builder.ToString();
    }

    private static char ReadUnit(ReadOnlySpan<byte> data, int unitIndex, bool bigEndian)
    {
        var first = data[unitIndex * 2];
        var second = data[unitIndex * 2 + 1];
        return bigEndian ? (char)((first << 8) | second) : (char)((second << 8) | first);
    }

    private static void AppendCodePoint(StringBuilder builder, int codePoint)
    {
        if (codePoint < 0x10000)
        {
            builder.Append((char)codePoint);
            return;
        }

        var offset = codePoint - 0x10000;
        builder.Append((char)(0xD800 + (offset >> 10)));
        builder.Append((char)(0xDC00 + (offset & 0x3FF)));
    }
}
