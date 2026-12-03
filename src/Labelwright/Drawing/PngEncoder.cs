using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace Labelwright.Drawing;

internal static class PngEncoder
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    public static byte[] Encode(MonoCanvas canvas, int dotsPerMillimetre)
    {
        return Encode(canvas.Width, canvas.Height, canvas.Stride, canvas.Bits, dotsPerMillimetre);
    }

    public static byte[] Encode(int width, int height, int stride, byte[] pixels, int dotsPerMillimetre)
    {
        long rawLength = (long)(stride + 1) * height;
        int capacity = (int)Math.Clamp((rawLength / 8) + 256, 1024, 1 << 24);
        using var output = new MemoryStream(capacity);
        output.Write(Signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(4), (uint)height);
        header[8] = 1;
        header[9] = 0;
        header[10] = 0;
        header[11] = 0;
        header[12] = 0;
        WriteChunk(output, "IHDR"u8, header);

        Span<byte> physical = stackalloc byte[9];
        uint pixelsPerMetre = (uint)(dotsPerMillimetre * 1000);
        BinaryPrimitives.WriteUInt32BigEndian(physical, pixelsPerMetre);
        BinaryPrimitives.WriteUInt32BigEndian(physical.Slice(4), pixelsPerMetre);
        physical[8] = 1;
        WriteChunk(output, "pHYs"u8, physical);

        WriteImageData(output, height, stride, pixels);
        WriteChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);
        return output.ToArray();
    }

    private static void WriteImageData(MemoryStream output, int height, int stride, byte[] pixels)
    {
        long lengthPosition = output.Position;
        Span<byte> placeholder = stackalloc byte[8];
        "IDAT"u8.CopyTo(placeholder.Slice(4));
        output.Write(placeholder);
        long dataStart = output.Position;

        int rowLength = stride + 1;
        int batchRows = Math.Max(1, 32768 / rowLength);
        byte[] batch = BufferPools.Bytes.Rent(batchRows * rowLength);
        try
        {
            using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                int filled = 0;
                for (int y = 0; y < height; y++)
                {
                    int target = filled * rowLength;
                    batch[target] = 0;
                    int source = y * stride;
                    for (int x = 0; x < stride; x++)
                    {
                        batch[target + 1 + x] = (byte)~pixels[source + x];
                    }

                    filled++;
                    if (filled == batchRows)
                    {
                        zlib.Write(batch, 0, filled * rowLength);
                        filled = 0;
                    }
                }

                if (filled > 0)
                {
                    zlib.Write(batch, 0, filled * rowLength);
                }
            }
        }
        finally
        {
            Array.Clear(batch, 0, batch.Length);
            BufferPools.Bytes.Return(batch);
        }

        long dataLength = output.Position - dataStart;
        output.TryGetBuffer(out ArraySegment<byte> buffer);
        BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan((int)lengthPosition, 4), (uint)dataLength);
        ReadOnlySpan<byte> typeAndData = buffer.AsSpan((int)lengthPosition + 4, (int)dataLength + 4);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32.Compute(typeAndData.Slice(0, 4), typeAndData.Slice(4)));
        output.Write(crc);
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        output.Write(length);
        output.Write(type);
        output.Write(data);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32.Compute(type, data));
        output.Write(crc);
    }
}
