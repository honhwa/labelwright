using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Labelwright;

namespace Demo;

internal static class PdfExporter
{
    public static byte[] Export(IReadOnlyList<LabelImage> labels, int dpmm, int rotationDegrees)
    {
        if (labels.Count == 0)
        {
            return Array.Empty<byte>();
        }

        int safeDpmm = Math.Max(1, dpmm);
        int rotation = NormalizeRotation(rotationDegrees);
        int pageCount = labels.Count;
        int totalObjects = 2 + (pageCount * 3);
        var offsets = new long[totalObjects + 1];

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

        offsets[1] = output.Position;
        WriteAscii(output, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        offsets[2] = output.Position;
        var kids = new StringBuilder();
        for (int i = 0; i < pageCount; i++)
        {
            if (i > 0)
            {
                kids.Append(' ');
            }

            kids.Append(3 + (i * 3)).Append(" 0 R");
        }

        WriteAscii(output, $"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {pageCount} >>\nendobj\n");

        for (int i = 0; i < pageCount; i++)
        {
            LabelImage label = labels[i];
            int pageId = 3 + (i * 3);
            int contentsId = pageId + 1;
            int imageId = pageId + 2;

            RotateBitmap(label, rotation, out int outWidth, out int outHeight, out byte[] rawBits);
            byte[] compressed = Compress(rawBits);

            string widthPt = (outWidth / (double)safeDpmm * 72.0 / 25.4).ToString("0.###", CultureInfo.InvariantCulture);
            string heightPt = (outHeight / (double)safeDpmm * 72.0 / 25.4).ToString("0.###", CultureInfo.InvariantCulture);

            offsets[pageId] = output.Position;
            WriteAscii(
                output,
                $"{pageId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {widthPt} {heightPt}] /Resources << /XObject << /Im0 {imageId} 0 R >> >> /Contents {contentsId} 0 R >>\nendobj\n");

            string contentStream = $"q {widthPt} 0 0 {heightPt} 0 0 cm /Im0 Do Q";
            offsets[contentsId] = output.Position;
            WriteAscii(
                output,
                $"{contentsId} 0 obj\n<< /Length {contentStream.Length} >>\nstream\n{contentStream}\nendstream\nendobj\n");

            offsets[imageId] = output.Position;
            WriteAscii(
                output,
                $"{imageId} 0 obj\n<< /Type /XObject /Subtype /Image /Width {outWidth} /Height {outHeight} /ColorSpace /DeviceGray /BitsPerComponent 1 /Decode [1 0] /Filter /FlateDecode /Length {compressed.Length} >>\nstream\n");
            output.Write(compressed, 0, compressed.Length);
            WriteAscii(output, "\nendstream\nendobj\n");
        }

        long xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {totalObjects + 1}\n");
        WriteAscii(output, "0000000000 65535 f \n");
        for (int id = 1; id <= totalObjects; id++)
        {
            WriteAscii(output, $"{offsets[id]:D10} 00000 n \n");
        }

        WriteAscii(
            output,
            $"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");

        return output.ToArray();
    }

    private static int NormalizeRotation(int degrees)
    {
        int normalized = ((degrees % 360) + 360) % 360;
        return normalized switch
        {
            90 => 90,
            180 => 180,
            270 => 270,
            _ => 0,
        };
    }

    private static void RotateBitmap(LabelImage label, int rotation, out int outWidth, out int outHeight, out byte[] outBits)
    {
        int srcWidth = label.Width;
        int srcHeight = label.Height;
        if (rotation == 0)
        {
            outWidth = srcWidth;
            outHeight = srcHeight;
            outBits = label.Bits.ToArray();
            return;
        }

        outWidth = rotation is 90 or 270 ? srcHeight : srcWidth;
        outHeight = rotation is 90 or 270 ? srcWidth : srcHeight;
        int outStride = (outWidth + 7) / 8;
        outBits = new byte[outStride * outHeight];

        ReadOnlySpan<byte> src = label.Bits.Span;
        int srcStride = label.Stride;

        for (int y = 0; y < srcHeight; y++)
        {
            int srcRow = y * srcStride;
            for (int x = 0; x < srcWidth; x++)
            {
                if ((src[srcRow + (x >> 3)] & (0x80 >> (x & 7))) == 0)
                {
                    continue;
                }

                int destX;
                int destY;
                switch (rotation)
                {
                    case 90:
                        destX = srcHeight - 1 - y;
                        destY = x;
                        break;
                    case 180:
                        destX = srcWidth - 1 - x;
                        destY = srcHeight - 1 - y;
                        break;
                    default:
                        destX = y;
                        destY = srcWidth - 1 - x;
                        break;
                }

                outBits[(destY * outStride) + (destX >> 3)] |= (byte)(0x80 >> (destX & 7));
            }
        }
    }

    private static byte[] Compress(byte[] raw)
    {
        using var stream = new MemoryStream();
        using (var zlib = new ZLibStream(stream, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw, 0, raw.Length);
        }

        return stream.ToArray();
    }

    private static void WriteAscii(Stream stream, string text)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }
}
