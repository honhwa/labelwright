using System;
using System.Buffers;
using Labelwright.Drawing;

namespace Labelwright.Text;

internal static class ScanlineFiller
{
    private const int SubRowsPerPixel = 8;
    private const float CoordinateLimit = 1_000_000f;
    private const int MaxBandCrossings = 2_000_000;
    private const long CrossingCost = 8;

    public static byte[] Fill(EdgeList edges, int width, int height, float coverageThreshold)
    {
        var stride = (width + 7) >> 3;
        var bits = new byte[stride * height];
        if (width <= 0 || height <= 0 || edges.Count == 0)
        {
            return bits;
        }

        var budget = WorkBudget.Current;
        var subRowCount = height * SubRowsPerPixel;
        var rowCounts = BufferPools.Ints.Rent(subRowCount + 1);
        var bandOffsets = BufferPools.Ints.Rent(subRowCount + 1);
        var cursors = BufferPools.Ints.Rent(subRowCount + 1);
        var coverage = BufferPools.Floats.Rent(width);
        float[]? crossingX = null;
        int[]? crossingDirection = null;
        var crossingUsed = 0;
        try
        {
            Array.Clear(rowCounts, 0, subRowCount + 1);
            for (var e = 0; e < edges.Count; e++)
            {
                if (TryGetRowRange(edges, e, subRowCount, out var firstRow, out var lastRow))
                {
                    rowCounts[firstRow]++;
                    rowCounts[lastRow + 1]--;
                }
            }

            long totalCrossings = 0;
            var running = 0;
            for (var row = 0; row < subRowCount; row++)
            {
                running += rowCounts[row];
                rowCounts[row] = running;
                totalCrossings += running;
            }

            budget?.Spend((totalCrossings * CrossingCost) + subRowCount);

            var largestBand = 0;
            var pixelRow = 0;
            while (pixelRow < height)
            {
                var bandEnd = NextBandEnd(rowCounts, pixelRow, height, out var bandCrossings);
                largestBand = Math.Max(largestBand, bandCrossings);
                pixelRow = bandEnd;
            }

            crossingX = BufferPools.Floats.Rent(largestBand);
            crossingDirection = BufferPools.Ints.Rent(largestBand);
            crossingUsed = largestBand;

            pixelRow = 0;
            while (pixelRow < height)
            {
                var bandEnd = NextBandEnd(rowCounts, pixelRow, height, out _);
                FillBand(edges, rowCounts, bandOffsets, cursors, crossingX, crossingDirection, coverage, bits, stride, width, subRowCount, pixelRow, bandEnd, coverageThreshold, budget);
                pixelRow = bandEnd;
            }
        }
        finally
        {
            Array.Clear(rowCounts, 0, subRowCount + 1);
            Array.Clear(bandOffsets, 0, subRowCount + 1);
            Array.Clear(cursors, 0, subRowCount + 1);
            Array.Clear(coverage, 0, width);
            BufferPools.Ints.Return(rowCounts);
            BufferPools.Ints.Return(bandOffsets);
            BufferPools.Ints.Return(cursors);
            BufferPools.Floats.Return(coverage);
            if (crossingX != null)
            {
                Array.Clear(crossingX, 0, crossingUsed);
                BufferPools.Floats.Return(crossingX);
            }

            if (crossingDirection != null)
            {
                Array.Clear(crossingDirection, 0, crossingUsed);
                BufferPools.Ints.Return(crossingDirection);
            }
        }

        return bits;
    }

    private static int NextBandEnd(int[] rowCounts, int firstPixelRow, int height, out int bandCrossings)
    {
        bandCrossings = 0;
        var pixelRow = firstPixelRow;
        while (pixelRow < height)
        {
            var rowTotal = 0L;
            for (var sub = 0; sub < SubRowsPerPixel; sub++)
            {
                rowTotal += rowCounts[(pixelRow * SubRowsPerPixel) + sub];
            }

            if (pixelRow > firstPixelRow && bandCrossings + rowTotal > MaxBandCrossings)
            {
                break;
            }

            bandCrossings += (int)rowTotal;
            pixelRow++;
        }

        return pixelRow;
    }

    private static void FillBand(EdgeList edges, int[] rowCounts, int[] bandOffsets, int[] cursors, float[] crossingX, int[] crossingDirection, float[] coverage, byte[] bits, int stride, int width, int subRowCount, int firstPixelRow, int endPixelRow, float coverageThreshold, WorkBudget? budget)
    {
        var firstSub = firstPixelRow * SubRowsPerPixel;
        var subCount = ((endPixelRow - firstPixelRow) * SubRowsPerPixel);
        bandOffsets[0] = 0;
        for (var i = 0; i < subCount; i++)
        {
            bandOffsets[i + 1] = bandOffsets[i] + rowCounts[firstSub + i];
        }

        Array.Copy(bandOffsets, cursors, subCount);
        for (var e = 0; e < edges.Count; e++)
        {
            if (!TryGetRowRange(edges, e, subRowCount, out var firstRow, out var lastRow))
            {
                continue;
            }

            firstRow = Math.Max(firstRow, firstSub);
            lastRow = Math.Min(lastRow, firstSub + subCount - 1);
            if (firstRow > lastRow)
            {
                continue;
            }

            var x0 = edges.X0(e);
            var y0 = edges.Y0(e);
            var x1 = edges.X1(e);
            var y1 = edges.Y1(e);
            var direction = y1 > y0 ? 1 : -1;
            var slope = (x1 - x0) / (y1 - y0);
            for (var row = firstRow; row <= lastRow; row++)
            {
                var sampleY = (row + 0.5f) / SubRowsPerPixel;
                var slot = cursors[row - firstSub]++;
                crossingX[slot] = x0 + (sampleY - y0) * slope;
                crossingDirection[slot] = direction;
            }
        }

        for (var pixelRow = firstPixelRow; pixelRow < endPixelRow; pixelRow++)
        {
            budget?.Spend(1);
            Array.Clear(coverage, 0, width);
            for (var sub = 0; sub < SubRowsPerPixel; sub++)
            {
                var row = ((pixelRow - firstPixelRow) * SubRowsPerPixel) + sub;
                var start = bandOffsets[row];
                var length = bandOffsets[row + 1] - start;
                if (length < 2)
                {
                    continue;
                }

                Array.Sort(crossingX, crossingDirection, start, length);
                var winding = 0;
                for (var i = start; i < start + length - 1; i++)
                {
                    winding += crossingDirection[i];
                    if (winding != 0)
                    {
                        AddSpan(coverage, width, crossingX[i], crossingX[i + 1]);
                    }
                }
            }

            WriteRow(bits, pixelRow * stride, coverage, width, coverageThreshold);
        }
    }

    private static bool TryGetRowRange(EdgeList edges, int index, int subRowCount, out int firstRow, out int lastRow)
    {
        var y0 = edges.Y0(index);
        var y1 = edges.Y1(index);
        var low = Math.Clamp(Math.Min(y0, y1), -CoordinateLimit, CoordinateLimit);
        var high = Math.Clamp(Math.Max(y0, y1), -CoordinateLimit, CoordinateLimit);
        firstRow = Math.Max((int)MathF.Ceiling(low * SubRowsPerPixel - 0.5f), 0);
        lastRow = Math.Min((int)MathF.Ceiling(high * SubRowsPerPixel - 0.5f) - 1, subRowCount - 1);
        return firstRow <= lastRow;
    }

    private static void AddSpan(float[] coverage, int width, float left, float right)
    {
        var from = Math.Max(left, 0f);
        var to = Math.Min(right, width);
        if (to <= from)
        {
            return;
        }

        var firstPixel = (int)from;
        var lastPixel = Math.Min((int)to, width - 1);
        if (firstPixel == lastPixel)
        {
            coverage[firstPixel] += to - from;
            return;
        }

        coverage[firstPixel] += firstPixel + 1 - from;
        for (var pixel = firstPixel + 1; pixel < lastPixel; pixel++)
        {
            coverage[pixel] += 1f;
        }

        coverage[lastPixel] += to - lastPixel;
    }

    private static void WriteRow(byte[] bits, int rowStart, float[] coverage, int width, float coverageThreshold)
    {
        var needed = SubRowsPerPixel * coverageThreshold;
        for (var x = 0; x < width; x++)
        {
            if (coverage[x] >= needed)
            {
                bits[rowStart + (x >> 3)] |= (byte)(0x80 >> (x & 7));
            }
        }
    }
}
