using System.Collections.Generic;
using System.Linq;
using Labelwright.Drawing;
using Labelwright.Barcodes;
using Labelwright.Engines;
using Labelwright.Zpl;
using Xunit;

namespace Labelwright.Tests;

public class BarcodePlumbingTests
{
    private static RenderResult Run(string body, RecordingBarcodeEngine engine, RenderOptions? options = null)
    {
        return ZplRenderer.Render("^XA^PW300^LL300" + body + "^XZ", options, new FakeTextEngine(), engine);
    }

    public static IEnumerable<object[]> Commands()
    {
        foreach (BarcodeCommandSpec spec in BarcodeCommands.All)
        {
            yield return new object[] { spec.Code };
        }
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void EveryBarcodeCommandReachesTheEngineAsATypedRequest(string code)
    {
        var engine = new RecordingBarcodeEngine();
        BarcodeCommandSpec spec = BarcodeCommands.All.First(s => s.Code == code);
        RenderResult result = Run("^BY3,2.5,40^FO0,0^" + code + "N,30,Y,N,Y,A^FDdata^FS", engine);
        BarcodeRequest request = Assert.Single(engine.Requests);
        Assert.Equal(spec.Symbology, request.Symbology);
        Assert.Equal("^" + code, request.Command);
        Assert.Equal("data", request.Data);
        Assert.Equal(3, request.ModuleWidth);
        Assert.Equal(2.5, request.Ratio);
        Assert.Equal(spec.Names, request.ParameterNames);
        RenderWarning warning = Assert.Single(result.Warnings, w => w.Kind == WarningKind.UnsupportedBarcode);
        Assert.Equal("^" + code, warning.Command);
    }

    [Fact]
    public void CatalogListsEveryBarcodeCommandOfTheGuide()
    {
        string[] expected = { "B0", "B1", "B2", "B3", "B4", "B5", "B7", "B8", "B9", "BA", "BB", "BC", "BD", "BE", "BF", "BI", "BJ", "BK", "BL", "BM", "BO", "BP", "BQ", "BR", "BS", "BT", "BU", "BX", "BZ" };
        foreach (string code in expected)
        {
            Assert.NotNull(CommandCatalog.Lookup(false, code[0], code[1]));
        }
    }

    [Fact]
    public void Pdf417ParametersAreParsedIntoTheRequest()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^B7R,12,3,5,10,Y^FDdata^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.Equal('R', request.Orientation);
        Assert.Equal(12, request.Height);
        Assert.Equal("3", request.Parameter("securityLevel"));
        Assert.Equal(5, request.IntParameter("columns", 0, 0, 100));
        Assert.Equal(10, request.IntParameter("rows", 0, 0, 100));
        Assert.Equal("Y", request.Parameter("truncate"));
        Assert.Equal(string.Empty, request.Parameter("nonexistent"));
        Assert.Equal(7, request.IntParameter("nonexistent", 7, 0, 10));
    }

    [Fact]
    public void CodabarParametersIncludeStartAndStopCharacters()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^BKN,Y,30,N,Y,A,B^FD1234^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.True(request.CheckDigit);
        Assert.Equal(30, request.Height);
        Assert.False(request.Interpretation);
        Assert.True(request.InterpretationAbove);
        Assert.Equal("A", request.Parameter("startCharacter"));
        Assert.Equal("B", request.Parameter("stopCharacter"));
    }

    [Fact]
    public void DataMatrixParametersAreAvailableByName()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^BXN,6,200,20,20,6,~,1^FDdata^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.Equal(6, request.Height);
        Assert.Equal("200", request.Parameter("quality"));
        Assert.Equal("20", request.Parameter("columns"));
        Assert.Equal("6", request.Parameter("format"));
        Assert.Equal("~", request.Parameter("escape"));
        Assert.Equal("1", request.Parameter("aspect"));
    }

    [Fact]
    public void MaxiCodeHasNoOrientationAndTakesItsModeFirst()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FWR^FO0,0^BD2,1,3^FDdata^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.Equal('2', request.Mode);
        Assert.Equal("1", request.Parameter("symbolNumber"));
        Assert.Equal("3", request.Parameter("symbolTotal"));
        Assert.Equal('R', request.Orientation);
    }

    [Fact]
    public void QrCodeRequestCarriesModelAndMagnification()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^BQN,1,7,H,3^FDQA,hi^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.Equal(BarcodeSymbology.QrCode, request.Symbology);
        Assert.Equal(1, request.Model);
        Assert.Equal(7, request.Magnification);
        Assert.Equal("H", request.Parameter("errorCorrection"));
        Assert.Equal("QA,hi", request.Data);
    }

    [Fact]
    public void RequestFallsBackToFieldAndBarcodeDefaults()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FWI^BY4,3,55^FO0,0^BE^FD123^FS", engine);
        BarcodeRequest request = engine.Requests.Single();
        Assert.Equal('I', request.Orientation);
        Assert.Equal(55, request.Height);
        Assert.Equal(4, request.ModuleWidth);
        Assert.True(request.Interpretation);
        Assert.False(request.InterpretationAbove);
        Assert.Equal(8, request.Dpmm);
    }

    [Fact]
    public void HugeHeightsAreClamped()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^B7N,99999999^FDdata^FS", engine);
        Assert.Equal(8192, engine.Requests.Single().Height);
    }

    [Fact]
    public void NonDefaultCommandsDoNotReachTheEngineWithoutData()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^B7N,10^FS", engine);
        Assert.Empty(engine.Requests);
    }

    [Fact]
    public void LinearResultsFromAnyEngineAreDrawn()
    {
        var engine = new RecordingBarcodeEngine { Responder = request => BarcodeResult.From(new LinearSymbol { Runs = new[] { 2, 2, 2, 2 }, TotalWidth = 8, Text = "x" }) };
        MonoCanvas canvas = TestSupport.Render("^XA^PW40^LL40^FO0,0^BEN,20,N,N^FD1234^FS^XZ", null, null, null, engine);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 1, 19);
        TestSupport.AssertWhite(canvas, 2, 0);
        TestSupport.AssertBlack(canvas, 4, 0);
        TestSupport.AssertWhite(canvas, 1, 20);
    }

    [Fact]
    public void RectangularResultsAreDrawnWithTheRowHeightOfTheCommand()
    {
        var modules = new[] { true, false, true, true, true, false };
        var engine = new RecordingBarcodeEngine { Responder = request => BarcodeResult.From(new RectMatrixSymbol(3, 2, modules)) };
        MonoCanvas canvas = TestSupport.Render("^XA^PW40^LL40^BY2^FO0,0^B7N,3^FDabc^FS^XZ", null, null, null, engine);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 1, 2);
        TestSupport.AssertWhite(canvas, 2, 0);
        TestSupport.AssertBlack(canvas, 2, 3);
        TestSupport.AssertWhite(canvas, 0, 6);
        TestSupport.AssertBlack(canvas, 3, 3);
        TestSupport.AssertBlack(canvas, 4, 0);
        TestSupport.AssertWhite(canvas, 5, 5);
        TestSupport.AssertWhite(canvas, 5, 6);
    }

    [Fact]
    public void SquareMatrixResultsUseTheMagnificationOfTheCommand()
    {
        var modules = new[] { true, false, false, true };
        var engine = new RecordingBarcodeEngine { Responder = request => BarcodeResult.From(new MatrixSymbol(2, modules)) };
        MonoCanvas canvas = TestSupport.Render("^XA^PW40^LL40^FO4,4^BQN,2,3^FDQA,abc^FS^XZ", null, null, null, engine);
        TestSupport.AssertBlack(canvas, 4, 14);
        TestSupport.AssertBlack(canvas, 6, 16);
        TestSupport.AssertWhite(canvas, 7, 14);
        TestSupport.AssertBlack(canvas, 7, 17);
        TestSupport.AssertBlack(canvas, 9, 19);
        TestSupport.AssertWhite(canvas, 10, 20);
    }

    [Fact]
    public void RejectedDataIsReportedAsInvalidDataNotUnsupported()
    {
        var engine = new RecordingBarcodeEngine { Responder = request => BarcodeResult.Empty() };
        RenderResult result = Run("^FO0,0^BEN,20^FDabc^FS", engine);
        RenderWarning warning = Assert.Single(result.Warnings);
        Assert.Equal(WarningKind.InvalidData, warning.Kind);
    }

    [Fact]
    public void EngineExceptionsAreContained()
    {
        var engine = new RecordingBarcodeEngine { Responder = request => throw new System.InvalidOperationException("boom") };
        RenderResult result = Run("^FO0,0^BEN,20^FDabc^FS^FO0,50^GB4,4,4^FS", engine);
        Assert.True(result.Labels[0].IsBlack(0, 50));
    }

    [Fact]
    public void ReverseAppliesToStackedAndMatrixResults()
    {
        var engine = new RecordingBarcodeEngine { Responder = request => BarcodeResult.From(new MatrixSymbol(2, new[] { true, true, true, true })) };
        MonoCanvas canvas = TestSupport.Render("^XA^PW40^LL40^FO0,0^GB20,20,20^FS^FO0,0^FR^BQN,2,2^FDQA,abc^FS^XZ", null, null, null, engine);
        TestSupport.AssertWhite(canvas, 1, 11);
        TestSupport.AssertBlack(canvas, 10, 3);
    }

    [Fact]
    public void FakeEngineReceivesTheRequestParameters()
    {
        var engine = new FakeBarcodeEngine();
        TestSupport.Render("^XA^PW100^LL100^FO0,0^BCN,30,N,N,N,A^FD123^FS^XZ", null, null, engine);
        Assert.Equal('A', engine.LastMode);
        Assert.Equal("123", engine.LastData);
    }

    [Fact]
    public void ControlCharactersFromHexEscapesReachTheBarcodeEngine()
    {
        var engine = new RecordingBarcodeEngine();
        Run("^FO0,0^BXN,5,200^FH^FD01_1D10AB_1E_04^FS", engine);
        Assert.Equal("0110AB", engine.Requests.Single().Data);
    }

    [Fact]
    public void ControlCharactersAreNeverDrawnAsText()
    {
        var text = new FakeTextEngine();
        TestSupport.Render("^XA^PW200^LL50^FO0,0^A0N,10,10^FH^FDA_1DB_04C^FS^XZ", null, text);
        Assert.Equal(new[] { "ABC" }, text.RenderedLines);
    }

    [Fact]
    public void StructuredMaxiCodeFromHexEscapesRenders()
    {
        RenderResult result = ZplRenderer.Render("^XA^PW400^LL400^FO10,10^BDN^FH^FD[)>_1E01_1D96452021234_1D840_1D001_1D1Z12345675_1DUPSN_1D06X610_1D159_1D1234567_1D1/1_1D10_1DN_1D_1DSPRINGFIELD_1DOH_1E_04^FS^XZ");
        Assert.Empty(result.Warnings);
    }
}
