using System;
using System.Text;

namespace Labelwright.Text.Encodings;

internal static class ZplCodePages
{
    public const int DefaultCodeIdentifier = 13;
    public const int MaxRemapIdentifier = 13;

    private const char Replacement = '�';

    public static bool IsSupported(int codeIdentifier)
    {
        return (codeIdentifier >= 0 && codeIdentifier <= 13)
            || codeIdentifier == 17
            || (codeIdentifier >= 27 && codeIdentifier <= 31)
            || (codeIdentifier >= 33 && codeIdentifier <= 36);
    }

    public static bool IsDoubleByteAsian(int codeIdentifier)
    {
        return codeIdentifier >= 14 && codeIdentifier <= 26 && codeIdentifier != 17;
    }

    public static bool SupportsRemap(int codeIdentifier)
    {
        return codeIdentifier >= 0 && codeIdentifier <= MaxRemapIdentifier;
    }

    public static bool TryDecode(int codeIdentifier, ReadOnlySpan<byte> data, out string text, ByteRemap? remap = null)
    {
        if (!IsSupported(codeIdentifier))
        {
            text = DecodeAsciiOnly(data);
            return false;
        }

        text = Decode(codeIdentifier, data, remap);
        return true;
    }

    public static string Decode(int codeIdentifier, ReadOnlySpan<byte> data, ByteRemap? remap = null)
    {
        switch (codeIdentifier)
        {
            case 28:
                return UnicodeDecoders.DecodeUtf8(data);
            case 29:
            case 17:
                return UnicodeDecoders.DecodeUtf16(data, true);
            case 30:
                return UnicodeDecoders.DecodeUtf16(data, false);
        }

        if (codeIdentifier >= 0 && codeIdentifier <= 13)
        {
            return DecodeSingleByte(data, CodePageTables.Cp850, codeIdentifier, remap);
        }

        var table = SelectWindowsTable(codeIdentifier);
        return table == null ? DecodeAsciiOnly(data) : DecodeSingleByte(data, table, -1, null);
    }

    private static string? SelectWindowsTable(int codeIdentifier)
    {
        return codeIdentifier switch
        {
            27 => CodePageTables.Cp1252,
            31 => CodePageTables.Cp1250,
            33 => CodePageTables.Cp1251,
            34 => CodePageTables.Cp1253,
            35 => CodePageTables.Cp1254,
            36 => CodePageTables.Cp1255,
            _ => null,
        };
    }

    private static string DecodeSingleByte(ReadOnlySpan<byte> data, string highHalf, int variantIndex, ByteRemap? remap)
    {
        var builder = new StringBuilder(data.Length);
        foreach (var raw in data)
        {
            var value = remap == null ? raw : remap.Apply(raw);
            if (value >= 0x80)
            {
                builder.Append(highHalf[value - 0x80]);
            }
            else
            {
                builder.Append(variantIndex >= 0 ? NationalVariants.Apply(variantIndex, (char)value) : (char)value);
            }
        }

        return builder.ToString();
    }

    private static string DecodeAsciiOnly(ReadOnlySpan<byte> data)
    {
        var builder = new StringBuilder(data.Length);
        foreach (var value in data)
        {
            builder.Append(value < 0x80 ? (char)value : Replacement);
        }

        return builder.ToString();
    }
}
