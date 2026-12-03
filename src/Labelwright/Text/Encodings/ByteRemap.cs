using System;

namespace Labelwright.Text.Encodings;

internal sealed class ByteRemap
{
    public const int MaxPairs = 256;

    private readonly byte[] map = new byte[256];

    public ByteRemap()
    {
        for (var i = 0; i < map.Length; i++)
        {
            map[i] = (byte)i;
        }
    }

    public static ByteRemap FromPairs(ReadOnlySpan<int> sourceDestinationPairs)
    {
        var remap = new ByteRemap();
        var limit = Math.Min(sourceDestinationPairs.Length / 2, MaxPairs);
        for (var i = 0; i < limit; i++)
        {
            remap.Set(sourceDestinationPairs[2 * i], sourceDestinationPairs[2 * i + 1]);
        }

        return remap;
    }

    public bool Set(int source, int destination)
    {
        if (source < 0 || source > 255 || destination < 0 || destination > 255)
        {
            return false;
        }

        map[source] = (byte)destination;
        return true;
    }

    public byte Apply(byte value)
    {
        return map[value];
    }
}
