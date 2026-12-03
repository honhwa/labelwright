using System.Linq;
using Labelwright.Drawing;
using Labelwright.Engines;
using Xunit;

namespace Labelwright.Tests;

public class StoredObjectTests
{
    private static RenderResult Run(string zpl, RenderOptions? options = null, FakeTextEngine? text = null)
    {
        return ZplRenderer.Render(zpl, options, text ?? new FakeTextEngine(), new FakeBarcodeEngine());
    }

    private const string StoreLogo = "~DGR:LOGO.GRF,4,2,FF00FF00";

    [Fact]
    public void StoredFormatIsRecalledWithFieldNumberValues()
    {
        var text = new FakeTextEngine();
        RenderResult result = Run(
            "^XA^DFR:FMT.ZPL^FS^FO0,0^GB10,10,10^FS^FO20,0^FN1^A0N,10,10^FS^XZ^XA^PW100^LL50^XFR:FMT.ZPL^FN1^FDAB^FS^XZ",
            null,
            text);
        LabelImage image = Assert.Single(result.Labels);
        Assert.Equal(100, image.Width);
        Assert.True(image.IsBlack(5, 5));
        Assert.True(image.IsBlack(20, 0));
        Assert.True(image.IsBlack(39, 9));
        Assert.False(image.IsBlack(40, 5));
        Assert.Equal(new[] { "AB" }, text.RenderedLines);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void StoredFormatCanBeRecalledMoreThanOnceWithDifferentValues()
    {
        var text = new FakeTextEngine();
        RenderResult result = Run(
            "^XA^DFR:T.ZPL^FS^FO0,0^FN1^A0N,10,10^FS^FO0,20^FN2^A0N,10,10^FS^XZ" +
            "^XA^PW40^LL40^XFR:T.ZPL^FN1^FDone^FS^FN2^FDtwo^FS^XZ" +
            "^XA^PW40^LL40^XFR:T.ZPL^FN1^FDred^FS^XZ",
            null,
            text);
        Assert.Equal(2, result.Labels.Count);
        Assert.Equal(new[] { "one", "two", "red" }, text.RenderedLines);
    }

    [Fact]
    public void StoredFormatsShareOneNamespaceAcrossDevices()
    {
        RenderResult result = Run("^XA^DFR:A.ZPL^FS^FO0,0^GB4,4,4^FS^XZ^XA^PW10^LL10^XFE:A.ZPL^XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
        result = Run("^XA^DFA^FS^FO0,0^GB4,4,4^FS^XZ^XA^PW10^LL10^XFA.ZPL^XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void StoredFormatsAreNotRenderedWhenStored()
    {
        RenderResult result = Run("^XA^DFR:A.ZPL^FS^FO0,0^GB4,4,4^FS^XZ");
        Assert.Empty(result.Labels);
    }

    [Fact]
    public void RecalledFormatKeepsFieldsOfTheRecallingLabel()
    {
        RenderResult result = Run("^XA^DFR:A.ZPL^FS^FO0,0^GB4,4,4^FS^XZ^XA^PW40^LL40^FO20,20^GB4,4,4^FS^XFR:A.ZPL^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(20, 20));
    }

    [Fact]
    public void RecallingAFormatFromInsideAFormatIsRefusedWithoutRecursion()
    {
        RenderResult result = Run("^XA^DFR:A.ZPL^FS^XFR:A.ZPL^FO0,0^GB4,4,4^FS^XZ^XA^PW10^LL10^XFR:A.ZPL^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(0, 0));
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "^XF");
    }

    [Fact]
    public void StoredFormatCountAndSizeAreBounded()
    {
        var options = new RenderOptions { MaxStoredFormats = 1 };
        RenderResult result = Run("^XA^DFA.ZPL^FS^XZ^XA^DFB.ZPL^FS^XZ", options);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.LimitedOutput && w.Command == "^DF");

        options = new RenderOptions { MaxStoredFormatBytes = 20 };
        result = Run("^XA^DFA.ZPL^FS" + new string('x', 100) + "^XZ", options);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.LimitedOutput && w.Command == "^DF");
    }

    [Fact]
    public void ReplacingAStoredFormatDoesNotCountTwice()
    {
        var options = new RenderOptions { MaxStoredFormats = 1, MaxStoredFormatBytes = 40 };
        RenderResult result = Run("^XA^DFA.ZPL^FS^XZ^XA^DFA.ZPL^FS^XZ^XA^DFA.ZPL^FS^XZ", options);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void UnterminatedStoredFormatIsStoredUpToTheEnd()
    {
        RenderResult result = Run("^XA^DFA.ZPL^FS^FO0,0^GB4,4,4^FS^XA^PW10^LL10^XFA.ZPL^XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void FieldVariableCountIsBounded()
    {
        var options = new RenderOptions { MaxFieldVariables = 2 };
        RenderResult result = Run("^XA^PW10^LL10^XFA.ZPL^FN1^FDa^FS^FN2^FDb^FS^FN3^FDc^FS^XZ", options);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.LimitedOutput && w.Command == "^FN");
    }

    [Fact]
    public void DownloadedGraphicIsRecalledWithMagnification()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^FO10,10^XGR:LOGO.GRF,2,3^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(10, 10));
        Assert.True(image.IsBlack(25, 15));
        Assert.False(image.IsBlack(26, 10));
        Assert.False(image.IsBlack(10, 16));
        Assert.False(image.IsBlack(9, 10));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void ImageMoveDrawsTheGraphicWithoutMagnification()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^FO10,10^IMR:LOGO.GRF^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(10, 10));
        Assert.True(image.IsBlack(17, 11));
        Assert.False(image.IsBlack(18, 10));
        Assert.False(image.IsBlack(10, 12));
    }

    [Fact]
    public void ImageLoadDrawsTheGraphicAtTheLabelOrigin()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^ILR:LOGO.GRF^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(7, 1));
        Assert.False(image.IsBlack(8, 0));
    }

    [Fact]
    public void GraphicsShareOneNamespaceAcrossDevices()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^FO0,0^IME:LOGO^FS^XZ");
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void ImageDeleteSupportsWildcards()
    {
        RenderResult result = Run(StoreLogo + "~DGR:OTHER.GRF,2,2,FFFF^XA^IDR:*.GRF^FO0,0^IMR:LOGO.GRF^FS^IMR:OTHER.GRF^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.MissingStoredObject && w.Command == "^IM");
        Assert.Equal(2, result.Warnings.Count(w => w.Kind == WarningKind.MissingStoredObject));
    }

    [Fact]
    public void ImageDeleteWithAnExactNameKeepsTheOthers()
    {
        RenderResult result = Run(StoreLogo + "~DGR:OTHER.GRF,2,2,FFFF^XA^PW20^LL20^IDR:LOGO.GRF^FO0,0^IMR:OTHER.GRF^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(15, 0));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void EraseGraphicsClearsTheStore()
    {
        RenderResult result = Run(StoreLogo + "~EG^XA^PW20^LL20^FO0,0^IMR:LOGO.GRF^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.MissingStoredObject);
    }

    [Fact]
    public void ImageSavePrintsAndStoresTheLabel()
    {
        RenderResult result = Run("^XA^PW16^LL16^FO0,0^GB4,4,4^FS^ISR:SNAP.GRF^XZ^XA^PW32^LL16^FO8,8^IMR:SNAP.GRF^FS^XZ");
        Assert.Equal(2, result.Labels.Count);
        Assert.True(result.Labels[0].IsBlack(0, 0));
        Assert.True(result.Labels[1].IsBlack(8, 8));
        Assert.True(result.Labels[1].IsBlack(11, 11));
        Assert.False(result.Labels[1].IsBlack(12, 12));
    }

    [Fact]
    public void ImageSaveWithoutPrintingProducesNoImage()
    {
        RenderResult result = Run("^XA^PW16^LL16^FO0,0^GB4,4,4^FS^ISR:SNAP.GRF,N^XZ^XA^PW32^LL16^FO8,8^IMR:SNAP.GRF^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(8, 8));
    }

    [Fact]
    public void GraphicStoreCountAndSizeAreBounded()
    {
        var options = new RenderOptions { MaxStoredGraphics = 1 };
        RenderResult result = Run(StoreLogo + "~DGR:B.GRF,2,1,FFFF", options);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.LimitedOutput && w.Command == "~DG");

        options = new RenderOptions { MaxStoredGraphicBytes = 3 };
        result = Run(StoreLogo, options);
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.LimitedOutput && w.Command == "~DG");
    }

    [Fact]
    public void InvalidDownloadedGraphicStoresNothing()
    {
        RenderResult result = Run("~DGR:BAD.GRF,0,0,^XA^PW10^LL10^FO0,0^IMR:BAD.GRF^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.InvalidData && w.Command == "~DG");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.MissingStoredObject);
    }

    [Fact]
    public void DownloadedGraphicSupportsRunLengthCompression()
    {
        RenderResult result = Run("~DGR:RLE.GRF,4,2,JFJ0,^XA^PW20^LL20^FO0,0^IMR:RLE.GRF^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(0, 0));
        Assert.True(image.IsBlack(15, 0));
        Assert.False(image.IsBlack(16, 0));
        Assert.False(image.IsBlack(0, 1));
    }

    [Fact]
    public void RecallingAGraphicWithHugeMagnificationIsClampedAndBounded()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^FO0,0^XGR:LOGO.GRF,99999,99999^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.ClampedValue);
        Assert.True(Assert.Single(result.Labels).IsBlack(0, 0));
    }

    [Fact]
    public void StoredGraphicsAreSeparatePerRenderCall()
    {
        Run(StoreLogo);
        RenderResult second = Run("^XA^PW10^LL10^FO0,0^IMR:LOGO.GRF^FS^XZ");
        Assert.Contains(second.Warnings, w => w.Kind == WarningKind.MissingStoredObject);
    }

    [Fact]
    public void TypesetGraphicRecallSitsAboveTheOrigin()
    {
        RenderResult result = Run(StoreLogo + "^XA^PW64^LL32^FT10,20^XGR:LOGO.GRF,1,2^FS^XZ");
        LabelImage image = Assert.Single(result.Labels);
        Assert.True(image.IsBlack(10, 16));
        Assert.True(image.IsBlack(10, 19));
        Assert.False(image.IsBlack(10, 20));
        Assert.False(image.IsBlack(10, 15));
    }
}
