using System;
using System.IO;
using System.Threading;

namespace Labelwright.Text;

internal static class EmbeddedFonts
{
    public const string ProportionalResourceName = "Labelwright.Text.Fonts.IBMPlexSansCondensed-Bold.ttf";
    public const string MonospaceResourceName = "Labelwright.Text.Fonts.RobotoMono-Regular.ttf";

    private static readonly Lazy<TrueTypeFont?> ProportionalFont = new(() => Load(ProportionalResourceName), LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<TrueTypeFont?> MonospaceFont = new(() => Load(MonospaceResourceName), LazyThreadSafetyMode.ExecutionAndPublication);

    public static TrueTypeFont? Proportional => ProportionalFont.Value;

    public static TrueTypeFont? Monospace => MonospaceFont.Value;

    public static byte[] ReadBytes(string resourceName)
    {
        using var stream = typeof(EmbeddedFonts).Assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            return Array.Empty<byte>();
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static TrueTypeFont? Load(string resourceName)
    {
        var bytes = ReadBytes(resourceName);
        return TrueTypeFont.TryParse(bytes, out var font) ? font : null;
    }
}
