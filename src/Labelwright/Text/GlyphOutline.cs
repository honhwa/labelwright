using System;

namespace Labelwright.Text;

internal sealed class GlyphOutline
{
    public static readonly GlyphOutline Empty = new(Array.Empty<float>(), Array.Empty<float>(), Array.Empty<bool>(), Array.Empty<int>());

    public readonly float[] X;
    public readonly float[] Y;
    public readonly bool[] OnCurve;
    public readonly int[] ContourEnds;
    public readonly float MinY;
    public readonly float MaxY;

    public GlyphOutline(float[] x, float[] y, bool[] onCurve, int[] contourEnds)
    {
        X = x;
        Y = y;
        OnCurve = onCurve;
        ContourEnds = contourEnds;
        if (y.Length == 0)
        {
            return;
        }

        var min = y[0];
        var max = y[0];
        for (var i = 1; i < y.Length; i++)
        {
            if (y[i] < min)
            {
                min = y[i];
            }

            if (y[i] > max)
            {
                max = y[i];
            }
        }

        MinY = min;
        MaxY = max;
    }

    public bool IsEmpty => X.Length == 0;
}
