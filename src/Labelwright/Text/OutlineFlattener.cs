using System;
using System.Buffers;

namespace Labelwright.Text;

internal static class OutlineFlattener
{
    private const float FlatnessTolerance = 0.1f;
    private const int MaxCurveSegments = 24;

    private readonly record struct DevicePoint(float X, float Y, bool OnCurve);

    private static readonly ArrayPool<DevicePoint> DevicePoints = ArrayPool<DevicePoint>.Create(1 << 14, 8);

    public static void Emit(GlyphOutline outline, float originX, float baselineY, float scaleX, float scaleY, EdgeList edges)
    {
        var contourStart = 0;
        for (var contour = 0; contour < outline.ContourEnds.Length; contour++)
        {
            var contourEnd = outline.ContourEnds[contour];
            if (contourEnd >= outline.X.Length)
            {
                return;
            }

            var count = contourEnd - contourStart + 1;
            if (count >= 2)
            {
                EmitContour(outline, contourStart, count, originX, baselineY, scaleX, scaleY, edges);
            }

            contourStart = contourEnd + 1;
        }
    }

    private static void EmitContour(GlyphOutline outline, int first, int count, float originX, float baselineY, float scaleX, float scaleY, EdgeList edges)
    {
        var sequence = DevicePoints.Rent(count * 2);
        try
        {
            var total = 0;
            for (var i = 0; i < count; i++)
            {
                var current = ToDevice(outline, first + (i % count), originX, baselineY, scaleX, scaleY);
                var next = ToDevice(outline, first + ((i + 1) % count), originX, baselineY, scaleX, scaleY);
                sequence[total++] = current;
                if (!current.OnCurve && !next.OnCurve)
                {
                    sequence[total++] = new DevicePoint((current.X + next.X) * 0.5f, (current.Y + next.Y) * 0.5f, true);
                }
            }

            var startIndex = -1;
            for (var i = 0; i < total; i++)
            {
                if (sequence[i].OnCurve)
                {
                    startIndex = i;
                    break;
                }
            }

            if (startIndex < 0)
            {
                return;
            }

            var cursor = sequence[startIndex];
            var step = 1;
            while (step <= total)
            {
                var point = sequence[(startIndex + step) % total];
                if (point.OnCurve)
                {
                    edges.Add(cursor.X, cursor.Y, point.X, point.Y);
                    cursor = point;
                    step++;
                    continue;
                }

                var end = sequence[(startIndex + step + 1) % total];
                AddQuadratic(cursor, point, end, edges);
                cursor = end;
                step += 2;
            }
        }
        finally
        {
            DevicePoints.Return(sequence);
        }
    }

    private static DevicePoint ToDevice(GlyphOutline outline, int index, float originX, float baselineY, float scaleX, float scaleY)
    {
        return new DevicePoint(originX + outline.X[index] * scaleX, baselineY - outline.Y[index] * scaleY, outline.OnCurve[index]);
    }

    private static void AddQuadratic(DevicePoint from, DevicePoint control, DevicePoint to, EdgeList edges)
    {
        var deviationX = from.X - 2 * control.X + to.X;
        var deviationY = from.Y - 2 * control.Y + to.Y;
        var deviation = MathF.Sqrt(deviationX * deviationX + deviationY * deviationY) * 0.25f;
        var segments = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(deviation / FlatnessTolerance)), 1, MaxCurveSegments);
        var previousX = from.X;
        var previousY = from.Y;
        for (var i = 1; i <= segments; i++)
        {
            var t = (float)i / segments;
            var inverse = 1 - t;
            var x = inverse * inverse * from.X + 2 * inverse * t * control.X + t * t * to.X;
            var y = inverse * inverse * from.Y + 2 * inverse * t * control.Y + t * t * to.Y;
            edges.Add(previousX, previousY, x, y);
            previousX = x;
            previousY = y;
        }
    }
}
