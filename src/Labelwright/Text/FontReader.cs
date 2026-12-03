namespace Labelwright.Text;

internal readonly struct FontReader
{
    private readonly byte[] data;

    public FontReader(byte[] data)
    {
        this.data = data;
    }

    public long Length => data.Length;

    public bool InRange(long offset, long count)
    {
        return offset >= 0 && count >= 0 && offset <= data.Length && count <= data.Length - offset;
    }

    public void Require(long offset, long count)
    {
        if (!InRange(offset, count))
        {
            throw new FontFormatException();
        }
    }

    public int U8(long offset)
    {
        Require(offset, 1);
        return data[offset];
    }

    public int S8(long offset)
    {
        return (sbyte)U8(offset);
    }

    public int U16(long offset)
    {
        Require(offset, 2);
        return (data[offset] << 8) | data[offset + 1];
    }

    public int S16(long offset)
    {
        return (short)U16(offset);
    }

    public long U32(long offset)
    {
        Require(offset, 4);
        return ((long)data[offset] << 24) | ((long)data[offset + 1] << 16) | ((long)data[offset + 2] << 8) | data[offset + 3];
    }
}
