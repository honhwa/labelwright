using System.Collections.Generic;
using Labelwright.Engines;

namespace Labelwright.Zpl;

internal sealed class BarcodeCommandSpec
{
    public BarcodeCommandSpec(string code, BarcodeSymbology symbology, string description, params string[] names)
    {
        Code = code;
        Symbology = symbology;
        Description = description;
        Names = names;
    }

    public string Code { get; }

    public BarcodeSymbology Symbology { get; }

    public string Description { get; }

    public string[] Names { get; }

    public int IndexOf(string name)
    {
        for (int i = 0; i < Names.Length; i++)
        {
            if (Names[i] == name)
            {
                return i;
            }
        }

        return -1;
    }
}

internal static class BarcodeCommands
{
    private static readonly BarcodeCommandSpec[] Specs =
    {
        new BarcodeCommandSpec("B0", BarcodeSymbology.Aztec, "Aztec", "orientation", "magnification", "eci", "errorControl", "menuSymbol", "symbolCount", "id"),
        new BarcodeCommandSpec("BO", BarcodeSymbology.Aztec, "Aztec", "orientation", "magnification", "eci", "errorControl", "menuSymbol", "symbolCount", "id"),
        new BarcodeCommandSpec("B1", BarcodeSymbology.Code11, "Code 11", "orientation", "check", "height", "interpretation", "above"),
        new BarcodeCommandSpec("B2", BarcodeSymbology.Interleaved2of5, "Interleaved 2 of 5", "orientation", "height", "interpretation", "above", "check"),
        new BarcodeCommandSpec("B3", BarcodeSymbology.Code39, "Code 39", "orientation", "check", "height", "interpretation", "above"),
        new BarcodeCommandSpec("B4", BarcodeSymbology.Code49, "Code 49", "orientation", "height", "interpretation", "startMode"),
        new BarcodeCommandSpec("B5", BarcodeSymbology.Planet, "Planet Code", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("B7", BarcodeSymbology.Pdf417, "PDF417", "orientation", "height", "securityLevel", "columns", "rows", "truncate"),
        new BarcodeCommandSpec("B8", BarcodeSymbology.Ean8, "EAN-8", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("B9", BarcodeSymbology.UpcE, "UPC-E", "orientation", "height", "interpretation", "above", "check"),
        new BarcodeCommandSpec("BA", BarcodeSymbology.Code93, "Code 93", "orientation", "height", "interpretation", "above", "check"),
        new BarcodeCommandSpec("BB", BarcodeSymbology.Codablock, "Codablock", "orientation", "height", "securityLevel", "columns", "rows", "mode"),
        new BarcodeCommandSpec("BC", BarcodeSymbology.Code128, "Code 128", "orientation", "height", "interpretation", "above", "check", "mode"),
        new BarcodeCommandSpec("BD", BarcodeSymbology.MaxiCode, "MaxiCode", "mode", "symbolNumber", "symbolTotal"),
        new BarcodeCommandSpec("BE", BarcodeSymbology.Ean13, "EAN-13", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("BF", BarcodeSymbology.MicroPdf417, "MicroPDF417", "orientation", "height", "mode"),
        new BarcodeCommandSpec("BI", BarcodeSymbology.Industrial2of5, "Industrial 2 of 5", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("BJ", BarcodeSymbology.Standard2of5, "Standard 2 of 5", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("BK", BarcodeSymbology.Codabar, "ANSI Codabar", "orientation", "check", "height", "interpretation", "above", "startCharacter", "stopCharacter"),
        new BarcodeCommandSpec("BL", BarcodeSymbology.Logmars, "LOGMARS", "orientation", "height", "above"),
        new BarcodeCommandSpec("BM", BarcodeSymbology.Msi, "MSI", "orientation", "checkType", "height", "interpretation", "above", "insertCheck"),
        new BarcodeCommandSpec("BP", BarcodeSymbology.Plessey, "Plessey", "orientation", "check", "height", "interpretation", "above"),
        new BarcodeCommandSpec("BQ", BarcodeSymbology.QrCode, "QR Code", "orientation", "model", "magnification", "errorCorrection", "mask"),
        new BarcodeCommandSpec("BR", BarcodeSymbology.Gs1DataBar, "GS1 DataBar", "orientation", "magnification", "symbologyType", "height", "segments"),
        new BarcodeCommandSpec("BS", BarcodeSymbology.UpcEanExtension, "UPC/EAN extension", "orientation", "height", "interpretation", "above"),
        new BarcodeCommandSpec("BT", BarcodeSymbology.Tlc39, "TLC39", "orientation", "code39Width", "ratio", "code39Height", "microPdfRowHeight", "microPdfModuleWidth"),
        new BarcodeCommandSpec("BU", BarcodeSymbology.UpcA, "UPC-A", "orientation", "height", "interpretation", "above", "check"),
        new BarcodeCommandSpec("BX", BarcodeSymbology.DataMatrix, "Data Matrix", "orientation", "height", "quality", "columns", "rows", "format", "escape", "aspect"),
        new BarcodeCommandSpec("BZ", BarcodeSymbology.Postnet, "POSTNET", "orientation", "height", "interpretation", "above", "type"),
    };

    public static IReadOnlyList<BarcodeCommandSpec> All => Specs;

    public static BarcodeCommandSpec? Find(char first, char second)
    {
        string code = new string(new[] { char.ToUpperInvariant(first), char.ToUpperInvariant(second) });
        foreach (BarcodeCommandSpec spec in Specs)
        {
            if (spec.Code == code)
            {
                return spec;
            }
        }

        return null;
    }
}
