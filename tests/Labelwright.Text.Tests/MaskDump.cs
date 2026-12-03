using System;
using System.IO;
using System.Text;
using Labelwright.Text;

namespace Labelwright.Text.Tests;

internal static class MaskDump
{
    public static string ToAscii(GlyphMask mask)
    {
        var builder = new StringBuilder();
        var stride = (mask.Width + 7) / 8;
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                var set = (mask.Bits[y * stride + (x >> 3)] & (0x80 >> (x & 7))) != 0;
                builder.Append(set ? '#' : (y == mask.Baseline ? '_' : '.'));
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }

    public static byte[] ToPbm(GlyphMask mask)
    {
        using var buffer = new MemoryStream();
        var header = Encoding.ASCII.GetBytes($"P4\n{mask.Width} {mask.Height}\n");
        buffer.Write(header, 0, header.Length);
        buffer.Write(mask.Bits, 0, mask.Bits.Length);
        return buffer.ToArray();
    }

    public static string SamplesDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Labelwright", "Text")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? AppContext.BaseDirectory;
        var path = Path.Combine(root, ".artifacts", "text", "samples");
        Directory.CreateDirectory(path);
        return path;
    }

    public static bool HasInk(GlyphMask mask)
    {
        foreach (var value in mask.Bits)
        {
            if (value != 0)
            {
                return true;
            }
        }

        return false;
    }
}
