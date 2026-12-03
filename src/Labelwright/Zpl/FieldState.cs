using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Engines;
using Labelwright.Text.Encodings;

namespace Labelwright.Zpl;

internal sealed class BoxSpec
{
    public int Width { get; init; }

    public int Height { get; init; }

    public int Thickness { get; init; }

    public int Rounding { get; init; }

    public bool White { get; init; }
}

internal enum ShapeKind
{
    Circle,
    Ellipse,
    DiagonalRight,
    DiagonalLeft,
}

internal sealed class ShapeSpec
{
    public ShapeKind Kind { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int Thickness { get; init; }

    public bool White { get; init; }
}

internal sealed class BlockSpec
{
    public int Width { get; init; }

    public int MaxLines { get; init; }

    public int LineSpacing { get; init; }

    public char Justify { get; init; }

    public int HangingIndent { get; init; }
}

internal sealed class RecallSpec
{
    public string Name { get; init; } = string.Empty;

    public string Command { get; init; } = string.Empty;

    public int Position { get; init; }

    public int MagnificationX { get; init; }

    public int MagnificationY { get; init; }
}

internal sealed class SymbolSpec
{
    public int Position { get; init; }

    public char Orientation { get; init; }

    public int Height { get; init; }

    public int Width { get; init; }
}

internal sealed class BarcodeSpec
{
    public BarcodeSymbology Symbology { get; init; }

    public string Command { get; init; } = string.Empty;

    public int Position { get; init; }

    public string[] Names { get; init; } = Array.Empty<string>();

    public string[] Parameters { get; init; } = Array.Empty<string>();

    public char Orientation { get; init; }

    public int Height { get; init; }

    public bool Interpretation { get; init; }

    public bool InterpretationAbove { get; init; }

    public bool Check { get; init; }

    public char Mode { get; init; }

    public int Model { get; init; }

    public int Magnification { get; init; }
}

internal sealed class FieldState
{
    public int X { get; set; }

    public int Y { get; set; }

    public bool UseTypeset { get; set; }

    public int Justification { get; set; } = -1;

    public string? Data { get; set; }

    public int FieldNumber { get; set; }

    public bool Reverse { get; set; }

    public bool HexEnabled { get; set; }

    public char HexIndicator { get; set; } = '_';

    public char FontName { get; set; }

    public int FontHeight { get; set; }

    public int FontWidth { get; set; }

    public char FontOrientation { get; set; }

    public char Direction { get; set; } = 'H';

    public int DirectionGap { get; set; }

    public char ClockPrimary { get; set; }

    public char ClockSecondary { get; set; }

    public char ClockTertiary { get; set; }

    public BlockSpec? Block { get; set; }

    public BoxSpec? Box { get; set; }

    public ShapeSpec? Shape { get; set; }

    public MonoMask? Graphic { get; set; }

    public RecallSpec? Recall { get; set; }

    public SymbolSpec? Symbol { get; set; }

    public BarcodeSpec? Barcode { get; set; }

    public bool HasContent => Data != null || Box != null || Graphic != null || Shape != null || Recall != null;

    public void Reset()
    {
        UseTypeset = false;
        Justification = -1;
        Data = null;
        FieldNumber = 0;
        Reverse = false;
        HexEnabled = false;
        HexIndicator = '_';
        FontName = '\0';
        FontHeight = 0;
        FontWidth = 0;
        FontOrientation = '\0';
        Direction = 'H';
        DirectionGap = 0;
        ClockPrimary = '\0';
        ClockSecondary = '\0';
        ClockTertiary = '\0';
        Block = null;
        Box = null;
        Shape = null;
        Graphic = null;
        Recall = null;
        Symbol = null;
        Barcode = null;
    }
}

internal sealed class PrinterSettings
{
    public char FieldOrientation { get; set; } = 'N';

    public int DefaultJustification { get; set; }

    public char DefaultFont { get; set; } = 'A';

    public int DefaultFontHeight { get; set; } = 9;

    public int DefaultFontWidth { get; set; } = 5;

    public int ModuleWidth { get; set; } = 2;

    public double Ratio { get; set; } = 3.0;

    public int BarHeight { get; set; } = 10;

    public bool Utf8 { get; set; }

    public int CodePage { get; set; }

    public double UnitScale { get; set; } = 1.0;

    public ByteRemap? Remap { get; set; }

    public Dictionary<char, string> FontAliases { get; } = new Dictionary<char, string>();

    public int[] SecondaryOffset { get; } = new int[6];

    public int[] TertiaryOffset { get; } = new int[6];
}
