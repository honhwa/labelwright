using System;
using System.Buffers;
using Labelwright.Drawing;

namespace Labelwright.Text;

internal sealed class EdgeList : IDisposable
{
    public const int MaxEdges = 1_000_000;

    private float[] coordinates = BufferPools.Floats.Rent(256 * 4);

    public int Count { get; private set; }

    public float X0(int index) => coordinates[index * 4];

    public float Y0(int index) => coordinates[index * 4 + 1];

    public float X1(int index) => coordinates[index * 4 + 2];

    public float Y1(int index) => coordinates[index * 4 + 3];

    public void Add(float x0, float y0, float x1, float y1)
    {
        if (Count >= MaxEdges || y0 == y1 || !float.IsFinite(x0 + y0 + x1 + y1))
        {
            return;
        }

        if ((Count + 1) * 4 > coordinates.Length)
        {
            var larger = BufferPools.Floats.Rent(coordinates.Length * 2);
            Array.Copy(coordinates, larger, Count * 4);
            Array.Clear(coordinates, 0, Count * 4);
            BufferPools.Floats.Return(coordinates);
            coordinates = larger;
        }

        var slot = Count * 4;
        coordinates[slot] = x0;
        coordinates[slot + 1] = y0;
        coordinates[slot + 2] = x1;
        coordinates[slot + 3] = y1;
        Count++;
    }

    public void Dispose()
    {
        if (coordinates.Length > 0)
        {
            Array.Clear(coordinates, 0, Math.Min(coordinates.Length, Count * 4));
            BufferPools.Floats.Return(coordinates);
            coordinates = Array.Empty<float>();
        }
    }
}
