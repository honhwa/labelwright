using System.Buffers;

namespace Labelwright.Drawing;

internal static class BufferPools
{
    private const int MaxArrayLength = 1 << 17;
    private const int MaxArraysPerBucket = 4;

    public static readonly ArrayPool<byte> Bytes = ArrayPool<byte>.Create(MaxArrayLength, MaxArraysPerBucket);

    public static readonly ArrayPool<int> Ints = ArrayPool<int>.Create(MaxArrayLength, MaxArraysPerBucket);

    public static readonly ArrayPool<float> Floats = ArrayPool<float>.Create(MaxArrayLength, MaxArraysPerBucket);
}
