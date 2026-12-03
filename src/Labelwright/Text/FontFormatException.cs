using System;

namespace Labelwright.Text;

internal sealed class FontFormatException : Exception
{
    public FontFormatException()
        : base("Malformed font data.")
    {
    }
}
