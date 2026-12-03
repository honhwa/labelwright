using Labelwright.Barcodes;

namespace Labelwright.Engines;

internal interface IBarcodeEngine
{
    BarcodeResult Encode(BarcodeRequest request);
}
