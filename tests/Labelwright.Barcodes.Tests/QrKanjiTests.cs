using System.Text;
using Labelwright.Barcodes;
using Xunit;
using ZXing;
using ZXing.QrCode;

namespace Labelwright.Barcodes.Tests;

public class QrKanjiTests
{
    [Theory]
    [InlineData("\u65e5\u672c\u8a9e")]
    [InlineData("\u3053\u3093\u306b\u3061\u306f\u4e16\u754c")]
    public void KanjiSegmentDecodesThroughIndependentReader(string text)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        MatrixSymbol symbol = QrCode.EncodeZpl("MM,K" + text, 2);
        Assert.True(symbol.Size > 0);
        Labelwright.Barcodes.Tests.QrReadResult? own = Labelwright.Barcodes.Tests.QrTestReader.Read(symbol);
        Assert.NotNull(own);
        Assert.Equal(text, own!.Payload);
        string? decoded = ZxHelper.DecodeMatrix(symbol.Get, symbol.Size, symbol.Size, 4, BarcodeFormat.QR_CODE);
        Assert.Equal(text, decoded);
    }

    [Fact]
    public void KanjiIsSmallerThanByteMode()
    {
        string text = new string('\u65e5', 20);
        Assert.True(QrCode.EncodeZpl("LM,K" + text, 2).Size <= QrCode.EncodeZpl("LA," + text, 2).Size);
    }

    [Fact]
    public void NonKanjiFallsBackToBytes()
    {
        MatrixSymbol symbol = QrCode.EncodeZpl("MM,Kabc", 2);
        Assert.True(symbol.Size > 0);
        Assert.Equal("abc", Labelwright.Barcodes.Tests.QrTestReader.Read(symbol)!.Payload);
    }
}
