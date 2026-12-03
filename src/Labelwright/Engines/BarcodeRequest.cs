using System;

namespace Labelwright.Engines;

internal enum BarcodeSymbology
{
    Aztec,
    Code11,
    Interleaved2of5,
    Code39,
    Code49,
    Planet,
    Pdf417,
    Ean8,
    UpcE,
    Code93,
    Codablock,
    Code128,
    MaxiCode,
    Ean13,
    MicroPdf417,
    Industrial2of5,
    Standard2of5,
    Codabar,
    Logmars,
    Msi,
    Plessey,
    QrCode,
    Gs1DataBar,
    UpcEanExtension,
    Tlc39,
    UpcA,
    DataMatrix,
    Postnet,
}

internal sealed class BarcodeRequest
{
    public BarcodeRequest(BarcodeSymbology symbology, string command, string data, string[] parameterNames, string[] parameters)
    {
        Symbology = symbology;
        Command = command;
        Data = data;
        ParameterNames = parameterNames;
        Parameters = parameters;
    }

    public BarcodeSymbology Symbology { get; }

    public string Command { get; }

    public string Data { get; }

    public char Orientation { get; init; }

    public int ModuleWidth { get; init; }

    public double Ratio { get; init; }

    public int Height { get; init; }

    public bool Interpretation { get; init; }

    public bool InterpretationAbove { get; init; }

    public bool CheckDigit { get; init; }

    public char Mode { get; init; }

    public int Model { get; init; }

    public int Magnification { get; init; }

    public int Dpmm { get; init; }

    public string[] ParameterNames { get; }

    public string[] Parameters { get; }

    public string Parameter(string name)
    {
        for (int i = 0; i < ParameterNames.Length && i < Parameters.Length; i++)
        {
            if (string.Equals(ParameterNames[i], name, StringComparison.Ordinal))
            {
                return Parameters[i];
            }
        }

        return string.Empty;
    }

    public int IntParameter(string name, int fallback, int min, int max)
    {
        string text = Parameter(name);
        if (text.Length == 0 || !int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
