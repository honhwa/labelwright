using System;

namespace Labelwright.Text;

internal sealed class GlyphMask
{
    public int Width;
    public int Height;
    public int Baseline;
    public byte[] Bits = Array.Empty<byte>();
}
