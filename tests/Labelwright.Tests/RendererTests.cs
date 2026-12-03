using System;
using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class RendererTests
{
    [Fact]
    public void OutlinedBoxHasBorderAndHollowInside()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO10,10^GB30,20,3^FS"));
        TestSupport.AssertBlack(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 39, 29);
        TestSupport.AssertBlack(canvas, 12, 15);
        TestSupport.AssertWhite(canvas, 13, 15);
        TestSupport.AssertWhite(canvas, 25, 20);
        TestSupport.AssertWhite(canvas, 40, 10);
        TestSupport.AssertWhite(canvas, 9, 10);
        TestSupport.AssertWhite(canvas, 10, 30);
    }

    [Fact]
    public void ThicknessLargerThanHalfTheSideFillsTheBox()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO10,10^GB30,20,10^FS"));
        TestSupport.AssertBlack(canvas, 25, 20);
        Assert.Equal(30 * 20, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void MissingWidthAndHeightDefaultToThickness()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO10,10^GB,,5^FS"));
        Assert.Equal(25, TestSupport.CountBlack(canvas));
        canvas = TestSupport.Render(TestSupport.Label("^FO10,10^GB^FS"));
        Assert.Equal(1, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void WhiteBoxErasesBlack()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO0,0^GB50,50,50^FS^FO10,10^GB5,5,5,W^FS"));
        TestSupport.AssertWhite(canvas, 12, 12);
        TestSupport.AssertBlack(canvas, 9, 12);
        TestSupport.AssertBlack(canvas, 15, 12);
    }

    [Fact]
    public void RoundedBoxCutsTheCorners()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO10,10^GB40,40,4,B,8^FS"));
        TestSupport.AssertWhite(canvas, 10, 10);
        TestSupport.AssertWhite(canvas, 49, 49);
        TestSupport.AssertBlack(canvas, 30, 10);
        TestSupport.AssertBlack(canvas, 10, 30);
        TestSupport.AssertWhite(canvas, 30, 30);
    }

    [Fact]
    public void LabelHomeOffsetsFields()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^LH5,7^FO10,10^GB4,4,4^FS"));
        TestSupport.AssertBlack(canvas, 15, 17);
        TestSupport.AssertWhite(canvas, 10, 10);
    }

    [Fact]
    public void LabelShiftMovesFieldsLeft()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^LS5^FO10,10^GB4,4,4^FS"));
        TestSupport.AssertBlack(canvas, 5, 10);
        TestSupport.AssertWhite(canvas, 9, 10);
    }

    [Fact]
    public void TypesetBoxSitsAboveTheOrigin()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FT10,30^GB10,10,10^FS"));
        TestSupport.AssertBlack(canvas, 10, 20);
        TestSupport.AssertBlack(canvas, 19, 29);
        TestSupport.AssertWhite(canvas, 10, 30);
        TestSupport.AssertWhite(canvas, 10, 19);
    }

    [Fact]
    public void FieldReverseInvertsUnderlyingPixels()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO0,0^GB40,40,40^FS^FO10,10^FR^GB10,10,10^FS"));
        TestSupport.AssertWhite(canvas, 15, 15);
        TestSupport.AssertBlack(canvas, 5, 5);
        TestSupport.AssertBlack(canvas, 25, 25);
    }

    [Fact]
    public void FieldReverseOnWhiteBackgroundPrintsBlack()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO10,10^FR^GB10,10,10^FS"));
        TestSupport.AssertBlack(canvas, 15, 15);
    }

    [Fact]
    public void FieldReverseDoesNotLeakIntoNextField()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO0,0^GB40,40,40^FS^FO10,10^FR^GB10,10,10^FS^FO50,50^GB5,5,5^FS"));
        TestSupport.AssertBlack(canvas, 52, 52);
    }

    [Fact]
    public void LabelReverseAppliesToAllFieldsUntilDisabled()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FO0,0^GB40,40,40^FS^LRY^FO10,10^GB10,10,10^FS^LRN^FO50,50^GB5,5,5^FS"));
        TestSupport.AssertWhite(canvas, 15, 15);
        TestSupport.AssertBlack(canvas, 52, 52);
    }

    [Fact]
    public void PrintOrientationInvertedRotatesWholeLabel()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^POI^FO0,0^GB4,2,2^FS", 40, 30));
        TestSupport.AssertBlack(canvas, 39, 29);
        TestSupport.AssertBlack(canvas, 36, 28);
        TestSupport.AssertWhite(canvas, 0, 0);
        TestSupport.AssertWhite(canvas, 35, 29);
    }

    [Fact]
    public void PrintOrientationNormalLeavesLabelAlone()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^PON^FO0,0^GB4,2,2^FS", 40, 30));
        TestSupport.AssertBlack(canvas, 0, 0);
    }

    [Fact]
    public void PrintWidthAndLabelLengthSetTheCanvas()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW300^LL200^XZ");
        Assert.Equal(300, canvas.Width);
        Assert.Equal(200, canvas.Height);
    }

    [Fact]
    public void PrintWidthAfterFieldsStillApplies()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^FO0,0^GB4,4,4^FS^PW300^LL200^XZ");
        Assert.Equal(300, canvas.Width);
        Assert.Equal(200, canvas.Height);
        TestSupport.AssertBlack(canvas, 0, 0);
    }

    [Fact]
    public void DefaultSizeIsFourBySixInchesAt203Dpi()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^XZ");
        Assert.Equal(812, canvas.Width);
        Assert.Equal(1218, canvas.Height);
    }

    [Fact]
    public void OptionsControlDefaultSize()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^XZ", new RenderOptions { WidthDots = 400, HeightDots = 300 });
        Assert.Equal(400, canvas.Width);
        Assert.Equal(300, canvas.Height);
    }

    [Fact]
    public void PrintWidthIsClampedToTheConfiguredMaximum()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW99999999^LL10^XZ");
        Assert.Equal(4096, canvas.Width);
        canvas = TestSupport.Render("^XA^PW0^LL-5^XZ");
        Assert.Equal(1, canvas.Width);
        Assert.Equal(1, canvas.Height);
    }

    [Fact]
    public void MultipleLabelsProduceMultipleCanvases()
    {
        var canvases = ZplRenderer.RenderCanvases(
            "^XA^PW20^LL20^FO0,0^GB5,5,5^FS^XZ^XA^PW30^LL10^FO1,1^GB2,2,2^FS^XZ^XA^XZ",
            null,
            new FakeTextEngine(),
            new FakeBarcodeEngine());
        Assert.Equal(3, canvases.Count);
        Assert.Equal(20, canvases[0].Width);
        TestSupport.AssertBlack(canvases[0], 0, 0);
        TestSupport.AssertWhite(canvases[0], 1, 1 + 4);
        Assert.Equal(30, canvases[1].Width);
        TestSupport.AssertWhite(canvases[1], 0, 0);
        TestSupport.AssertBlack(canvases[1], 1, 1);
        Assert.Equal(0, TestSupport.CountBlack(canvases[2]));
    }

    [Fact]
    public void FieldsDoNotLeakBetweenLabels()
    {
        var canvases = ZplRenderer.RenderCanvases(
            "^XA^PW20^LL20^FO0,0^GB5,5,5^XZ^XA^FO10,10^GB3,3,3^FS^XZ",
            null,
            new FakeTextEngine(),
            new FakeBarcodeEngine());
        Assert.Equal(2, canvases.Count);
        TestSupport.AssertBlack(canvases[0], 0, 0);
        TestSupport.AssertBlack(canvases[1], 10, 10);
        TestSupport.AssertWhite(canvases[1], 0, 0);
    }

    [Fact]
    public void UnterminatedLabelIsStillRendered()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW20^LL20^FO0,0^GB5,5,5^FS");
        TestSupport.AssertBlack(canvas, 0, 0);
    }

    [Fact]
    public void FieldWithoutSeparatorIsFlushedAtLabelEnd()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW20^LL20^FO2,2^GB5,5,5^XZ");
        TestSupport.AssertBlack(canvas, 2, 2);
    }

    [Fact]
    public void NewOriginFlushesPendingField()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW40^LL40^FO2,2^GB5,5,5^FO20,20^GB5,5,5^FS^XZ");
        TestSupport.AssertBlack(canvas, 2, 2);
        TestSupport.AssertBlack(canvas, 20, 20);
    }

    [Fact]
    public void CommandsOutsideLabelsAreIgnored()
    {
        var canvases = ZplRenderer.RenderCanvases("^FO0,0^GB5,5,5^FS junk ^XA^PW10^LL10^XZ ^FO0,0^GB5,5,5^FS", null, new FakeTextEngine(), new FakeBarcodeEngine());
        Assert.Single(canvases);
        Assert.Equal(0, TestSupport.CountBlack(canvases[0]));
    }

    [Theory]
    [InlineData("^XA^PQ5,0,1,Y^MMT^XZ")]
    [InlineData("~TA000~JSN^XA^ZZ1,2,3^QQ^XZ")]
    [InlineData("^XA^FX this is a comment ^FO5,5^GB3,3,3^FS^XZ")]
    [InlineData("^XA^FO^FS^FS^FS^FD^FS^FH^FS^XZ")]
    [InlineData("^XA^A^A@^AZ^CF^CI^BY^BC^B2^B3^BQ^GB^GF^FB^FW^LH^LS^LR^PO^PW^LL^XZ")]
    [InlineData("^XA^FO,,,,,^FD,,,^FS^XZ")]
    public void UnknownAndMalformedCommandsNeverThrow(string zpl)
    {
        ZplRenderer.RenderPng(zpl);
    }

    [Fact]
    public void CommentCommandHidesFollowingDataUntilNextCommand()
    {
        MonoCanvas canvas = TestSupport.Render("^XA^PW20^LL20^FX ~FO5,5~ not a command^FO5,5^GB3,3,3^FS^XZ");
        TestSupport.AssertBlack(canvas, 5, 5);
        Assert.Equal(9, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void RenderPngReturnsOneValidPngPerLabel()
    {
        var images = ZplRenderer.RenderPng("^XA^PW20^LL10^FO0,0^GB5,5,5^FS^XZ^XA^PW30^LL12^XZ");
        Assert.Equal(2, images.Count);
        DecodedPng first = PngReader.Decode(images[0]);
        Assert.Equal(20, first.Width);
        Assert.Equal(10, first.Height);
        Assert.True(first.IsBlack(0, 0));
        Assert.False(first.IsBlack(6, 6));
        DecodedPng second = PngReader.Decode(images[1]);
        Assert.Equal(30, second.Width);
        Assert.Equal(12, second.Height);
    }

    [Fact]
    public void RenderPngRejectsNullArgument()
    {
        Assert.Throws<ArgumentNullException>(() => ZplRenderer.RenderPng(null!));
    }

    [Fact]
    public void EmptyInputProducesNoLabels()
    {
        Assert.Empty(ZplRenderer.RenderPng(string.Empty));
        Assert.Empty(ZplRenderer.RenderPng("no zpl here"));
    }

    [Fact]
    public void DefaultEngineRendersPlaceholderTextAndBarcodes()
    {
        var images = ZplRenderer.RenderPng("^XA^FO20,20^A0N,40,40^FDHello^FS^FO20,100^BCN,60,Y,N^FD12345^FS^FO20,300^BQN,2,4^FDQA,hi^FS^XZ");
        DecodedPng decoded = PngReader.Decode(Assert.Single(images));
        int black = 0;
        for (int y = 0; y < decoded.Height; y++)
        {
            for (int x = 0; x < decoded.Width; x++)
            {
                if (decoded.IsBlack(x, y))
                {
                    black++;
                }
            }
        }

        Assert.True(black > 500);
    }

    [Fact]
    public void HostileEnginesAreContained()
    {
        var hostile = new HostileEngine();
        var canvases = ZplRenderer.RenderCanvases(
            "^XA^PW100^LL100^FO0,0^A0N,10,10^FDtext^FS^FO0,20^BCN,10,Y^FD123^FS^FO0,40^B3N,N,10^FD123^FS^FO0,60^B2N,10^FD1234^FS^FO0,80^BQN,2,3^FDQA,x^FS^FO0,90^GB5,5,5^FS^XZ",
            null,
            hostile,
            hostile);
        Assert.Single(canvases);
        TestSupport.AssertBlack(canvases[0], 0, 90);
    }
}
