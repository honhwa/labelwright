using System;
using System.IO;
using System.Reflection;

namespace Labelwright.Barcodes;

internal static class QrKanjiTable
{
    private const string ResourceName = "Labelwright.Barcodes.QrKanji.bin";

    private static readonly Lazy<Tables> Loaded = new Lazy<Tables>(Load);

    public static bool TryGetShiftJis(char character, out int code)
    {
        Tables tables = Loaded.Value;
        int index = Array.BinarySearch(tables.Unicode, character);
        if (index < 0)
        {
            code = 0;
            return false;
        }

        code = tables.ShiftJis[index];
        return true;
    }

    private static Tables Load()
    {
        using Stream? stream = typeof(QrKanjiTable).Assembly.GetManifestResourceStream(ResourceName);
        if (stream == null)
        {
            return new Tables(Array.Empty<char>(), Array.Empty<ushort>());
        }

        using var reader = new BinaryReader(stream);
        int count = reader.ReadUInt16();
        var unicode = new char[count];
        var shiftJis = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            unicode[i] = (char)reader.ReadUInt16();
        }

        for (int i = 0; i < count; i++)
        {
            shiftJis[i] = reader.ReadUInt16();
        }

        return new Tables(unicode, shiftJis);
    }

    private sealed class Tables
    {
        public Tables(char[] unicode, ushort[] shiftJis)
        {
            Unicode = unicode;
            ShiftJis = shiftJis;
        }

        public char[] Unicode { get; }

        public ushort[] ShiftJis { get; }
    }
}
