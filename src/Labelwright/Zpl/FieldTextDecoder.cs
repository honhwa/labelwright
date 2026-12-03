using System;
using System.Collections.Generic;
using System.Text;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal static class FieldTextDecoder
{
    public static string Decode(string raw, bool hexEnabled, char indicator, PrinterSettings settings, ITextEngine engine)
    {
        var builder = new StringBuilder(raw.Length);
        var pending = new List<byte>();

        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (hexEnabled && c == indicator && i + 2 < raw.Length && TryHex(raw[i + 1], out int high) && TryHex(raw[i + 2], out int low))
            {
                int value = (high << 4) | low;
                pending.Add((byte)value);
                i += 2;
                continue;
            }

            FlushPending(builder, pending, settings, engine);
            if (char.IsHighSurrogate(c) && i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1]))
            {
                builder.Append(c).Append(raw[i + 1]);
                i++;
            }
            else
            {
                AppendSafe(builder, c);
            }
        }

        FlushPending(builder, pending, settings, engine);
        return builder.ToString();
    }

    private static void FlushPending(StringBuilder builder, List<byte> pending, PrinterSettings settings, ITextEngine engine)
    {
        if (pending.Count == 0)
        {
            return;
        }

        byte[] bytes = pending.ToArray();
        pending.Clear();
        string decoded;
        if (!engine.TryDecodeCodePage(settings.CodePage, bytes, settings.Remap, out decoded))
        {
            if (settings.Remap != null)
            {
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = settings.Remap.Apply(bytes[i]);
                }
            }

            decoded = settings.Utf8 ? Encoding.UTF8.GetString(bytes) : Encoding.Latin1.GetString(bytes);
        }

        for (int i = 0; i < decoded.Length; i++)
        {
            char c = decoded[i];
            if (char.IsHighSurrogate(c) && i + 1 < decoded.Length && char.IsLowSurrogate(decoded[i + 1]))
            {
                builder.Append(c).Append(decoded[i + 1]);
                i++;
            }
            else
            {
                AppendSafe(builder, c);
            }
        }
    }

    private static void AppendSafe(StringBuilder builder, char c)
    {
        if (c == 0x7F || c == 0)
        {
            return;
        }

        builder.Append(char.IsSurrogate(c) ? '?' : c);
    }

    private static bool TryHex(char c, out int value)
    {
        if (c >= '0' && c <= '9')
        {
            value = c - '0';
            return true;
        }

        if (c >= 'A' && c <= 'F')
        {
            value = c - 'A' + 10;
            return true;
        }

        if (c >= 'a' && c <= 'f')
        {
            value = c - 'a' + 10;
            return true;
        }

        value = 0;
        return false;
    }
}
