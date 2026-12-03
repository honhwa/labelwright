#nullable enable
using System;

namespace Labelwright.Barcodes;

internal sealed class HexGridSymbol
{
    public const int GridRows = 33;
    public const int GridColumns = 30;

    public int Rows;
    public int Columns;
    public int Mode;
    private readonly bool[] modules;
    private readonly bool[] reserved;

    public HexGridSymbol()
    {
        modules = Array.Empty<bool>();
        reserved = Array.Empty<bool>();
    }

    public HexGridSymbol(int mode, bool[] modules, bool[] reserved)
    {
        Rows = GridRows;
        Columns = GridColumns;
        Mode = mode;
        this.modules = modules;
        this.reserved = reserved;
    }

    public bool Get(int row, int column)
    {
        if (row < 0 || column < 0 || row >= Rows || column >= Columns)
        {
            return false;
        }

        return modules[row * Columns + column];
    }

    public bool IsBullseyeOrOrientation(int row, int column)
    {
        if (row < 0 || column < 0 || row >= Rows || column >= Columns)
        {
            return false;
        }

        return reserved[row * Columns + column];
    }

    public static HexGridSymbol Empty()
    {
        return new HexGridSymbol();
    }
}
