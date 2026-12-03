using System;
using System.IO;
using System.Linq;
using Labelwright.Engines;
using Xunit;

namespace Labelwright.Tests;

public class ResultApiTests
{
    private static RenderResult Run(string zpl, RenderOptions? options = null)
    {
        return ZplRenderer.Render(zpl, options, new FakeTextEngine(), new FakeBarcodeEngine());
    }

    [Fact]
    public void ResultExposesLabelsDimensionsAndBits()
    {
        RenderResult result = Run("^XA^PW20^LL10^FO0,0^GB4,4,4^FS^XZ^XA^PW30^LL12^XZ");
        Assert.Equal(2, result.Labels.Count);
        LabelImage first = result.Labels[0];
        Assert.Equal(20, first.Width);
        Assert.Equal(10, first.Height);
        Assert.Equal(3, first.Stride);
        Assert.Equal(first.Stride * first.Height, first.Bits.Length);
        Assert.True(first.IsBlack(0, 0));
        Assert.True(first.IsBlack(3, 3));
        Assert.False(first.IsBlack(4, 4));
        Assert.False(first.IsBlack(-1, 0));
        Assert.Equal(0x80 | 0x40 | 0x20 | 0x10, first.Bits.Span[0]);
        Assert.Equal(30, result.Labels[1].Width);
    }

    [Fact]
    public void LabelImageEncodesPngThatMatchesRenderPng()
    {
        const string zpl = "^XA^PW40^LL30^FO2,2^GB20,10,3^FS^FO5,20^A0N,10,10^FDAB^FS^XZ";
        RenderResult result = ZplRenderer.Render(zpl);
        byte[] viaResult = result.Labels[0].ToPng();
        Assert.Equal(ZplRenderer.RenderPng(zpl)[0], viaResult);
        DecodedPng decoded = PngReader.Decode(viaResult);
        Assert.Equal(40, decoded.Width);
        Assert.Equal(30, decoded.Height);
        Assert.True(decoded.IsBlack(2, 2));

        using var stream = new MemoryStream();
        result.Labels[0].WritePng(stream);
        Assert.Equal(viaResult, stream.ToArray());
    }

    [Fact]
    public void WritePngRejectsNullStream()
    {
        RenderResult result = Run("^XA^PW8^LL8^XZ");
        Assert.Throws<ArgumentNullException>(() => result.Labels[0].WritePng(null!));
    }

    [Fact]
    public void RenderPngStillWorksAndMatchesTheResultApi()
    {
        const string zpl = "^XA^PW30^LL30^FO1,1^GB10,10,10^FS^XZ";
        Assert.Equal(ZplRenderer.Render(zpl).Labels.Select(label => label.ToPng()), ZplRenderer.RenderPng(zpl));
    }

    [Fact]
    public void UnknownCommandIsReportedWithPositionAndName()
    {
        RenderResult result = Run("^XA^PW8^LL8^ZZ1,2^XZ");
        RenderWarning warning = Assert.Single(result.Warnings);
        Assert.Equal(WarningKind.Unsupported, warning.Kind);
        Assert.Equal("^ZZ", warning.Command);
        Assert.Equal(11, warning.Position);
        Assert.Contains("unknown", warning.Message);
    }

    [Theory]
    [InlineData("^MMT", "^MM")]
    [InlineData("^PQ1,0,1,Y", "^PQ")]
    [InlineData("^JUS", "^JU")]
    [InlineData("^MNY", "^MN")]
    [InlineData("^PRC", "^PR")]
    [InlineData("^XB", "^XB")]
    [InlineData("^SZ2", "^SZ")]
    [InlineData("^KL1", "^KL")]
    public void KnownPrinterControlsAreReportedAsIgnoredAndNotUnsupported(string command, string expectedName)
    {
        RenderResult result = Run("^XA^PW8^LL8" + command + "^XZ");
        RenderWarning warning = Assert.Single(result.Warnings);
        Assert.Equal(WarningKind.IgnoredPrinterControl, warning.Kind);
        Assert.Equal(expectedName, warning.Command);
    }

    [Theory]
    [InlineData("~JS", "~JS")]
    [InlineData("~TA000", "~TA")]
    [InlineData("~JA", "~JA")]
    [InlineData("~SD15", "~SD")]
    public void TildePrinterControlsAreIgnoredEvenOutsideLabels(string command, string expectedName)
    {
        RenderResult result = Run(command + "^XA^PW8^LL8^XZ");
        RenderWarning warning = Assert.Single(result.Warnings);
        Assert.Equal(WarningKind.IgnoredPrinterControl, warning.Kind);
        Assert.Equal(expectedName, warning.Command);
    }

    [Fact]
    public void ClampedValuesAreReported()
    {
        RenderResult result = Run("^XA^PW20^LL20^FO99999999,0^GB2,2,2^FS^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.ClampedValue && w.Command == "^FO");
    }

    [Fact]
    public void ValuesInsideTheirRangeProduceNoWarnings()
    {
        RenderResult result = Run("^XA^PW40^LL40^FO1,1^GB10,10,2^FS^FO2,2^A0N,10,10^FDok^FS^XZ");
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void CommandsOutsideALabelAreReported()
    {
        RenderResult result = Run("^FO5,5^GB4,4,4^FS^XA^PW8^LL8^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.Unsupported && w.Command == "^FO");
    }

    [Fact]
    public void UnsupportedBarcodeSymbologiesDrawNothingAndWarn()
    {
        RenderResult result = ZplRenderer.Render("^XA^PW200^LL200^FO10,10^BFN,10,0^FDabc^FS^XZ");
        Assert.Equal(0, CountBlack(result.Labels[0]));
        RenderWarning warning = Assert.Single(result.Warnings);
        Assert.Equal(WarningKind.UnsupportedBarcode, warning.Kind);
        Assert.Equal("^BF", warning.Command);
    }

    [Fact]
    public void UnsupportedFontLettersFallBackToFontZeroWithAWarning()
    {
        var text = new FakeTextEngine();
        RenderResult result = ZplRenderer.Render("^XA^PW100^LL100^FO0,0^AZN,20,10^FDa^FS^XZ", null, text, new FakeBarcodeEngine());
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.UnsupportedFont && w.Command == "^A");
        Assert.Equal('0', text.RenderedFonts[0].Font);
    }

    [Fact]
    public void MissingStoredObjectsAreReported()
    {
        RenderResult result = Run("^XA^PW40^LL40^FO0,0^XGR:NOPE.GRF,1,1^FS^XFR:MISSING.ZPL^XZ");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.MissingStoredObject && w.Command == "^XG");
        Assert.Contains(result.Warnings, w => w.Kind == WarningKind.MissingStoredObject && w.Command == "^XF");
    }

    [Fact]
    public void WarningsAreCappedWithATrailingNotice()
    {
        var options = new RenderOptions { MaxWarnings = 5 };
        RenderResult result = Run("^XA^PW8^LL8" + string.Concat(Enumerable.Repeat("^ZZ", 50)) + "^XZ", options);
        Assert.Equal(6, result.Warnings.Count);
        Assert.Equal(WarningKind.LimitedOutput, result.Warnings[5].Kind);
    }

    [Fact]
    public void ZeroWarningLimitCollectsNothingButNoticeIsStillBounded()
    {
        var options = new RenderOptions { MaxWarnings = 0 };
        RenderResult result = Run("^XA^PW8^LL8^ZZ^ZZ^XZ", options);
        Assert.True(result.Warnings.Count <= 1);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(24)]
    public void DensityPresetsSetTheDotsPerMillimetreAndTheFileResolution(int dpmm)
    {
        var options = new RenderOptions();
        options.SetDensity((DensityPreset)dpmm);
        options.SetLabelSizeMillimetres(100, 50);
        RenderResult result = Run("^XA^XZ", options);
        Assert.Equal(100 * dpmm, result.Labels[0].Width);
        Assert.Equal(50 * dpmm, result.Labels[0].Height);
        Assert.Equal(dpmm * 1000, PngReader.Decode(result.Labels[0].ToPng()).PixelsPerMetre);
    }

    [Fact]
    public void LabelSizeCanBeGivenInDotsMillimetresOrInches()
    {
        var options = new RenderOptions();
        options.SetLabelSizeDots(300, 200);
        Assert.Equal(300, Run("^XA^XZ", options).Labels[0].Width);

        options.SetLabelSizeInches(4, 6);
        RenderResult inches = Run("^XA^XZ", options);
        Assert.Equal(813, inches.Labels[0].Width);
        Assert.Equal(1219, inches.Labels[0].Height);

        options.SetLabelSizeMillimetres(10, 20);
        RenderResult millimetres = Run("^XA^XZ", options);
        Assert.Equal(80, millimetres.Labels[0].Width);
        Assert.Equal(160, millimetres.Labels[0].Height);

        options.SetLabelSizeDots(50, 40);
        Assert.Equal(50, Run("^XA^XZ", options).Labels[0].Width);
    }

    [Fact]
    public void ZplSizeCommandsOverrideTheConfiguredLabelSize()
    {
        var options = new RenderOptions();
        options.SetLabelSizeMillimetres(100, 100);
        RenderResult result = Run("^XA^PW64^LL48^XZ", options);
        Assert.Equal(64, result.Labels[0].Width);
        Assert.Equal(48, result.Labels[0].Height);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-5.0)]
    [InlineData(1e30)]
    public void AbsurdMillimetreSizesAreClamped(double value)
    {
        var options = new RenderOptions();
        options.SetLabelSizeMillimetres(value, value);
        try
        {
            ZplRenderer.Render("^XA^XZ", options);
        }
        catch (ZplLimitException)
        {
        }
    }

    [Fact]
    public void ResultSizeIsBounded()
    {
        var options = new RenderOptions { MaxResultBytes = 1_000_000 };
        string label = "^XA^PW1000^LL1000^XZ";
        var exception = Assert.Throws<ZplLimitException>(() => Run(string.Concat(Enumerable.Repeat(label, 10)), options));
        Assert.Equal("MaxResultBytes", exception.LimitName);
    }

    private static int CountBlack(LabelImage image)
    {
        int count = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                if (image.IsBlack(x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }

    [Fact]
    public void ACancelledTokenStopsTheRender()
    {
        using var source = new System.Threading.CancellationTokenSource();
        source.Cancel();
        Assert.Throws<System.OperationCanceledException>(() => ZplRenderer.Render("^XA^FO0,0^GB10,10,10^FS^XZ", null, source.Token));
        Assert.Throws<System.OperationCanceledException>(() => ZplRenderer.RenderPng("^XA^FO0,0^GB10,10,10^FS^XZ", null, source.Token));
    }

    [Fact]
    public void ATokenThatIsNeverCancelledChangesNothing()
    {
        const string zpl = "^XA^FO0,0^GB10,10,10^FS^XZ";
        Assert.Equal(ZplRenderer.Render(zpl).Labels[0].Bits.ToArray(), ZplRenderer.Render(zpl, null, System.Threading.CancellationToken.None).Labels[0].Bits.ToArray());
    }

    [Fact]
    public void ARenderStopsWhenTheTokenFiresMidway()
    {
        var builder = new System.Text.StringBuilder("^XA");
        for (int i = 0; i < 400; i++)
        {
            builder.Append("^FO0,0^A0N,20,20^FDtext^FS");
        }

        builder.Append("^XZ");
        using var source = new System.Threading.CancellationTokenSource();
        var options = new RenderOptions { MaxWorkUnits = long.MaxValue / 8, MaxFieldsPerLabel = 100000, MaxRenderTime = System.TimeSpan.Zero };
        var engine = new CancelAfterRenderCallsEngine(source, 50);
        Assert.Throws<System.OperationCanceledException>(() => ZplRenderer.Render(builder.ToString(), options, engine, new FakeBarcodeEngine(), source.Token));
        Assert.True(engine.RenderCalls >= 50 && engine.RenderCalls < 400);
    }

    [Fact]
    public void APreCancelledTokenStopsTheRender()
    {
        using var source = new System.Threading.CancellationTokenSource();
        source.Cancel();
        Assert.Throws<System.OperationCanceledException>(() => ZplRenderer.Render("^XA^FO0,0^GB10,10,10^FS^XZ", null, source.Token));
    }

    private sealed class CancelAfterRenderCallsEngine : Labelwright.Engines.ITextEngine
    {
        private readonly FakeTextEngine inner = new FakeTextEngine();
        private readonly System.Threading.CancellationTokenSource source;
        private readonly int cancelAfter;

        public CancelAfterRenderCallsEngine(System.Threading.CancellationTokenSource source, int cancelAfter)
        {
            this.source = source;
            this.cancelAfter = cancelAfter;
        }

        public int RenderCalls { get; private set; }

        public Labelwright.Drawing.MonoMask? RenderLine(char fontName, int heightDots, int widthDots, System.ReadOnlySpan<char> text)
        {
            if (++RenderCalls == cancelAfter)
            {
                source.Cancel();
            }

            return inner.RenderLine(fontName, heightDots, widthDots, text);
        }

        public int MeasureLine(char fontName, int heightDots, int widthDots, System.ReadOnlySpan<char> text)
        {
            return inner.MeasureLine(fontName, heightDots, widthDots, text);
        }

        public int NominalBaseline(char fontName, int heightDots, int widthDots)
        {
            return inner.NominalBaseline(fontName, heightDots, widthDots);
        }
    }
}
