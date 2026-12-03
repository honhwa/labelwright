using System;
using System.Buffers.Text;
using System.IO;
using System.IO.Compression;
using System.Text;
using Labelwright.Drawing;

namespace Labelwright.Zpl;

internal static class GraphicFieldDecoder
{
    public static MonoMask? Decode(char format, long declaredTotal, long declaredRowBytes, ReadOnlySpan<char> data, int maxBytes, WorkBudget budget, Action<WarningKind, string>? report = null)
    {
        long total = Math.Clamp(declaredTotal, 0, maxBytes);
        if (total == 0 || declaredRowBytes <= 0)
        {
            return null;
        }

        long rowBytes = Math.Min(declaredRowBytes, total);
        long rows = (total + rowBytes - 1) / rowBytes;

        string payload = ExtractPayload(data, format, total, report);
        if (payload.Length == 0)
        {
            return null;
        }

        long expansionBound = Math.Max(200, rowBytes);
        long boundBytes = (long)payload.Length * expansionBound;
        long boundRows = (boundBytes + rowBytes - 1) / rowBytes;
        long allocatedRows = Math.Min(rows, boundRows);
        long allocatedBytes = allocatedRows * rowBytes;
        budget.Spend(allocatedBytes + payload.Length);
        var output = new byte[allocatedBytes];

        long written = format == 'A'
            ? DecodeAscii(payload, output, rowBytes)
            : DecodeBinary(payload, output);

        long usedRows = Math.Min(allocatedRows, (written + rowBytes - 1) / rowBytes);
        if (usedRows <= 0)
        {
            return null;
        }

        long widthBits = rowBytes * 8;
        if (widthBits > int.MaxValue || usedRows > int.MaxValue)
        {
            return null;
        }

        return new MonoMask((int)widthBits, (int)usedRows, output);
    }

    private static string ExtractPayload(ReadOnlySpan<char> data, char format, long total, Action<WarningKind, string>? report)
    {
        ReadOnlySpan<char> trimmed = format == 'A' ? data.Trim() : data;
        bool zlib = trimmed.StartsWith(":Z64:", StringComparison.OrdinalIgnoreCase);
        bool base64 = zlib || trimmed.StartsWith(":B64:", StringComparison.OrdinalIgnoreCase);
        if (!base64)
        {
            return trimmed.ToString();
        }

        ReadOnlySpan<char> body = trimmed.Slice(5);
        int terminator = body.IndexOf(':');
        if (terminator >= 0)
        {
            body = body.Slice(0, terminator);
        }

        if (terminator >= 0)
        {
            ReadOnlySpan<char> declared = trimmed.Slice(5).Slice(terminator + 1).Trim();
            if (declared.Length > 0 && !CrcMatches(body, declared))
            {
                report?.Invoke(WarningKind.InvalidData, "the " + (zlib ? "Z64" : "B64") + " data failed its CRC check and was decoded anyway");
            }
        }

        var cleaned = new StringBuilder(body.Length);
        foreach (char c in body)
        {
            if (!char.IsWhiteSpace(c))
            {
                cleaned.Append(c);
            }
        }

        var decoded = new byte[(cleaned.Length / 4 * 3) + 3];
        if (!Convert.TryFromBase64String(cleaned.ToString(), decoded, out int decodedLength))
        {
            return string.Empty;
        }

        long limit = (total * 2) + 4096;
        byte[] bytes = zlib ? Inflate(decoded.AsSpan(0, decodedLength), limit) : decoded.AsSpan(0, Math.Min(decodedLength, (int)Math.Min(limit, int.MaxValue))).ToArray();
        return Encoding.Latin1.GetString(bytes);
    }

    private static bool CrcMatches(ReadOnlySpan<char> body, ReadOnlySpan<char> declared)
    {
        if (!ushort.TryParse(declared, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out ushort expected))
        {
            return false;
        }

        return Crc16Ccitt(body) == expected;
    }

    private static ushort Crc16Ccitt(ReadOnlySpan<char> text)
    {
        int crc = 0;
        foreach (char c in text)
        {
            crc ^= (c & 0xFF) << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
            }

            crc &= 0xFFFF;
        }

        return (ushort)crc;
    }

    private static byte[] Inflate(ReadOnlySpan<byte> compressed, long limit)
    {
        try
        {
            using var source = new MemoryStream(compressed.ToArray());
            using var zlib = new ZLibStream(source, CompressionMode.Decompress);
            using var result = new MemoryStream();
            var buffer = new byte[4096];
            long totalRead = 0;
            while (totalRead < limit)
            {
                int wanted = (int)Math.Min(buffer.Length, limit - totalRead);
                int read = zlib.Read(buffer, 0, wanted);
                if (read <= 0)
                {
                    break;
                }

                result.Write(buffer, 0, read);
                totalRead += read;
            }

            return result.ToArray();
        }
        catch (InvalidDataException)
        {
            return Array.Empty<byte>();
        }
    }

    private static long DecodeBinary(string payload, byte[] output)
    {
        int count = Math.Min(payload.Length, output.Length);
        for (int i = 0; i < count; i++)
        {
            output[i] = (byte)payload[i];
        }

        return count;
    }

    private static long DecodeAscii(string payload, byte[] output, long rowBytes)
    {
        long totalNibbles = (long)output.Length * 2;
        long rowNibbles = rowBytes * 2;
        long position = 0;
        int i = 0;

        while (i < payload.Length && position < totalNibbles)
        {
            char c = payload[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == ',')
            {
                position += Math.Min(rowNibbles - (position % rowNibbles), totalNibbles - position);
                i++;
                continue;
            }

            if (c == '!')
            {
                long fill = Math.Min(rowNibbles - (position % rowNibbles), totalNibbles - position);
                WriteNibbles(output, ref position, 0xF, fill);
                i++;
                continue;
            }

            if (c == ':')
            {
                if (position >= rowNibbles && position % rowNibbles == 0 && position + rowNibbles <= totalNibbles)
                {
                    long targetByte = position / 2;
                    Array.Copy(output, targetByte - rowBytes, output, targetByte, rowBytes);
                    position += rowNibbles;
                }

                i++;
                continue;
            }

            long repeat = 0;
            bool counted = false;
            while (i < payload.Length)
            {
                char counter = payload[i];
                if (counter >= 'G' && counter <= 'Y')
                {
                    repeat += counter - 'F';
                }
                else if (counter >= 'g' && counter <= 'z')
                {
                    repeat += (counter - 'f') * 20L;
                }
                else
                {
                    break;
                }

                counted = true;
                i++;
            }

            if (i >= payload.Length)
            {
                break;
            }

            if (!TryHex(payload[i], out int nibble))
            {
                if (!counted)
                {
                    i++;
                }

                continue;
            }

            i++;
            WriteNibbles(output, ref position, nibble, counted ? repeat : 1);
        }

        return (Math.Min(position, totalNibbles) + 1) / 2;
    }

    private static void WriteNibbles(byte[] output, ref long position, int nibble, long count)
    {
        long totalNibbles = (long)output.Length * 2;
        long limit = Math.Min(position + count, totalNibbles);
        if (nibble == 0)
        {
            position = limit;
            return;
        }

        while (position < limit)
        {
            int index = (int)(position >> 1);
            output[index] |= (byte)((position & 1) == 0 ? nibble << 4 : nibble);
            position++;
        }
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
