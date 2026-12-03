using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class BarcodeTests
{
    private static MonoCanvas Draw(string body, out FakeBarcodeEngine barcodes, out FakeTextEngine text, int width = 200, int height = 200)
    {
        barcodes = new FakeBarcodeEngine();
        text = new FakeTextEngine();
        return TestSupport.Render(TestSupport.Label(body, width, height), null, text, barcodes);
    }

    [Fact]
    public void Code128DrawsBarsAtTheOrigin()
    {
        MonoCanvas canvas = Draw("^FO10,10^BCN,50,N,N^FD123^FS", out FakeBarcodeEngine barcodes, out _);
        TestSupport.AssertBlack(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 11, 59);
        TestSupport.AssertWhite(canvas, 10, 60);
        TestSupport.AssertWhite(canvas, 12, 30);
        TestSupport.AssertWhite(canvas, 13, 30);
        TestSupport.AssertBlack(canvas, 14, 30);
        TestSupport.AssertBlack(canvas, 17, 30);
        TestSupport.AssertWhite(canvas, 18, 30);
        TestSupport.AssertWhite(canvas, 9, 30);
        Assert.Equal("123", barcodes.LastData);
        Assert.Equal('N', barcodes.LastMode);
        Assert.Equal(2, barcodes.LastModuleWidth);
    }

    [Fact]
    public void ModuleWidthAndHeightComeFromBarcodeDefaults()
    {
        MonoCanvas canvas = Draw("^BY3,2.5,40^FO10,10^BCN,,N^FDx^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal(3, barcodes.LastModuleWidth);
        TestSupport.AssertBlack(canvas, 10, 49);
        TestSupport.AssertWhite(canvas, 10, 50);
        TestSupport.AssertBlack(canvas, 12, 10);
        TestSupport.AssertWhite(canvas, 13, 10);
    }

    [Fact]
    public void BarcodeDefaultsPersistAcrossFields()
    {
        Draw("^BY4,2.5,30^FO0,0^BCN,,N^FDa^FS^FO0,50^BCN,,N^FDb^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal(4, barcodes.LastModuleWidth);
    }

    [Fact]
    public void BarcodeDefaultsAreClamped()
    {
        Draw("^BY99999,99,0^FO0,0^B3N,N,,N^FDx^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal(10, barcodes.LastModuleWidth);
        Assert.Equal(3.0, barcodes.LastRatio);
        Draw("^BY0,0.1^FO0,0^B3N,N,5,N^FDx^FS", out barcodes, out _);
        Assert.Equal(1, barcodes.LastModuleWidth);
        Assert.Equal(2.0, barcodes.LastRatio);
    }

    [Fact]
    public void InterpretationLineIsDrawnBelowByDefault()
    {
        MonoCanvas canvas = Draw("^FO10,10^BCN,50^FD123^FS", out _, out FakeTextEngine text);
        Assert.Equal("123", text.RenderedLines[0]);
        Assert.Equal(('A', 18, 10), text.RenderedFonts[0]);
        TestSupport.AssertWhite(canvas, 12, 62);
        TestSupport.AssertBlack(canvas, 10, 64);
        TestSupport.AssertBlack(canvas, 39, 81);
        TestSupport.AssertWhite(canvas, 40, 64);
    }

    [Fact]
    public void InterpretationLineCanBeAbove()
    {
        MonoCanvas canvas = Draw("^FO10,10^BCN,50,Y,Y^FD123^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 39, 27);
        TestSupport.AssertWhite(canvas, 10, 30);
        TestSupport.AssertBlack(canvas, 10, 32);
        TestSupport.AssertBlack(canvas, 11, 81);
        TestSupport.AssertWhite(canvas, 10, 82);
    }

    [Fact]
    public void InterpretationLineCanBeDisabled()
    {
        Draw("^FO10,10^BCN,50,N^FD123^FS", out _, out FakeTextEngine text);
        Assert.Empty(text.RenderedLines);
    }

    [Fact]
    public void TypesetPlacesBarsAboveTheOrigin()
    {
        MonoCanvas canvas = Draw("^FT10,100^BCN,50,N^FD123^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 10, 50);
        TestSupport.AssertBlack(canvas, 10, 99);
        TestSupport.AssertWhite(canvas, 10, 100);
        TestSupport.AssertWhite(canvas, 10, 49);
    }

    [Fact]
    public void RotatedBarcodeRunsDownTheLabel()
    {
        MonoCanvas canvas = Draw("^FO100,10^BCR,50,N^FD123^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 125, 10);
        TestSupport.AssertBlack(canvas, 125, 11);
        TestSupport.AssertWhite(canvas, 125, 12);
        TestSupport.AssertWhite(canvas, 125, 13);
        TestSupport.AssertBlack(canvas, 125, 14);
        TestSupport.AssertBlack(canvas, 101, 17);
        TestSupport.AssertWhite(canvas, 150, 10);
        TestSupport.AssertBlack(canvas, 149, 10);
        TestSupport.AssertWhite(canvas, 99, 10);
    }

    [Fact]
    public void FieldOrientationAppliesToBarcodes()
    {
        MonoCanvas canvas = Draw("^FWR^FO100,10^BC,50,N^FD123^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 125, 10);
        TestSupport.AssertWhite(canvas, 125, 12);
    }

    [Fact]
    public void Code128ModeIsForwarded()
    {
        Draw("^FO0,0^BCN,50,N,N,N,A^FD123^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal('A', barcodes.LastMode);
        Draw("^FO0,0^BCN,50,N,N,N,Q^FD123^FS", out barcodes, out _);
        Assert.Equal('N', barcodes.LastMode);
    }

    [Fact]
    public void Code39ForwardsCheckDigitAndRatio()
    {
        MonoCanvas canvas = Draw("^BY2,2.5^FO10,10^B3N,Y,40,N,N^FDABC^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.True(barcodes.LastCheck);
        Assert.Equal(2.5, barcodes.LastRatio);
        Assert.Equal("ABC", barcodes.LastData);
        TestSupport.AssertBlack(canvas, 10, 49);
        TestSupport.AssertWhite(canvas, 10, 50);
    }

    [Fact]
    public void Interleaved2of5ForwardsCheckDigit()
    {
        MonoCanvas canvas = Draw("^FO10,10^B2N,30,N,N,Y^FD1234^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.True(barcodes.LastCheck);
        Assert.Equal("1234", barcodes.LastData);
        TestSupport.AssertBlack(canvas, 10, 39);
        TestSupport.AssertWhite(canvas, 10, 40);
    }

    [Fact]
    public void QrCodeScalesModulesByMagnification()
    {
        MonoCanvas canvas = Draw("^FO10,10^BQN,2,3^FDQA,hi^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal("QA,hi", barcodes.LastData);
        Assert.Equal(2, barcodes.LastModel);
        TestSupport.AssertBlack(canvas, 10, 20);
        TestSupport.AssertBlack(canvas, 12, 22);
        TestSupport.AssertWhite(canvas, 13, 20);
        TestSupport.AssertWhite(canvas, 10, 23);
        TestSupport.AssertBlack(canvas, 13, 23);
        TestSupport.AssertBlack(canvas, 15, 25);
        TestSupport.AssertBlack(canvas, 18, 28);
        TestSupport.AssertBlack(canvas, 18, 20);
        TestSupport.AssertWhite(canvas, 19, 29);
        Assert.Equal(5 * 9, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void QrCodeModelOneIsForwarded()
    {
        Draw("^FO0,0^BQN,1,2^FDQA,hi^FS", out FakeBarcodeEngine barcodes, out _);
        Assert.Equal(1, barcodes.LastModel);
    }

    [Fact]
    public void QrCodeTypesetSitsAboveTheOrigin()
    {
        MonoCanvas canvas = Draw("^FT10,40^BQN,2,3^FDQA,hi^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 10, 31);
        TestSupport.AssertWhite(canvas, 10, 30 - 1);
        TestSupport.AssertWhite(canvas, 10, 40);
    }

    [Fact]
    public void QrCodeCanBeRotated()
    {
        MonoCanvas canvas = Draw("^FO50,10^BQR,2,3^FDQA,hi^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 58, 20);
        TestSupport.AssertBlack(canvas, 51, 28);
        TestSupport.AssertWhite(canvas, 59, 20);
    }

    [Fact]
    public void BarcodeFieldReverseXorsOverBackground()
    {
        MonoCanvas canvas = Draw("^FO0,0^GB100,100,100^FS^FO10,10^FR^BCN,50,N^FD123^FS", out _, out _);
        TestSupport.AssertWhite(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 12, 10);
    }

    [Fact]
    public void BarcodeWithoutDataDrawsNothing()
    {
        MonoCanvas canvas = Draw("^FO10,10^BCN,50,N^FS", out _, out _);
        Assert.Equal(0, TestSupport.CountBlack(canvas));
        canvas = Draw("^FO10,10^BCN,50,N^FD^FS", out _, out _);
        Assert.Equal(0, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void BarcodeHeightIsClamped()
    {
        MonoCanvas canvas = Draw("^FO0,0^BCN,2000000000,N^FD1^FS", out _, out _);
        TestSupport.AssertBlack(canvas, 0, 199);
    }
}
