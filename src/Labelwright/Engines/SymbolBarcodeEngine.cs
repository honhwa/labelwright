using Labelwright.Barcodes;

namespace Labelwright.Engines;

internal sealed class SymbolBarcodeEngine : IBarcodeEngine
{
    public BarcodeResult Encode(BarcodeRequest request)
    {
        if (!BarcodeFacade.IsSupported(request.Command))
        {
            return BarcodeResult.NotSupported("symbology " + request.Symbology + " (" + request.Command + ") is not supported by the barcode engine");
        }

        return BarcodeFacade.Encode(request.Command, request.Parameters, request.Data, request.ModuleWidth, request.Ratio);
    }
}
