using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Labelwright.Drawing;
using Labelwright.Engines;
using Xunit;

namespace Labelwright.Tests;

public class ResourceCeilingTests
{
    private static readonly TimeSpan GenerousTimeCeiling = TimeSpan.FromSeconds(30);
    private const long AllocationCeilingBytes = 200L * 1024 * 1024;

    private static string Repeat(string text, int count)
    {
        return new StringBuilder(text.Length * count).Insert(0, text, count).ToString();
    }

    private static string Generate(int length, string alphabet, int seed)
    {
        var random = new Random(seed);
        var builder = new StringBuilder(length);
        for (int i = 0; i < length; i++)
        {
            builder.Append(alphabet[random.Next(alphabet.Length)]);
        }

        return builder.ToString();
    }

    private static string StoredFormat(string fieldBody)
    {
        return "^XA^DFR:T.ZPL^FS" + Repeat(fieldBody, 2000) + "^XZ";
    }

    private static string Recall(string data)
    {
        return "^XA^PW4096^LL3900^XFR:T.ZPL^FN1^FD" + data + "^FS^XZ";
    }

    private static string NarrowTallField(string glyph)
    {
        return "^FO0,0^A0N,2000,1^FD" + Repeat(glyph, 4000) + "^FS";
    }

    private static void AssertBounded(string zpl)
    {
        var options = new RenderOptions { MaxRenderTime = TimeSpan.Zero };
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(zpl, options));
        watch.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal("MaxWorkUnits", exception.LimitName);
        Assert.True(allocated < AllocationCeilingBytes, "render allocated " + (allocated >> 20) + " MB");
        Assert.True(watch.Elapsed < GenerousTimeCeiling, "render took " + watch.Elapsed.TotalSeconds + " s");
    }

    [Fact]
    public void OneNarrowTallTextFieldIsBounded()
    {
        AssertBounded("^XA^PW4096^LL2100" + NarrowTallField("W") + "^XZ");
    }

    [Fact]
    public void OneNarrowTallAccentedTextFieldIsBounded()
    {
        AssertBounded("^XA^PW4096^LL2100" + NarrowTallField("Ŵ") + "^XZ");
    }

    [Fact]
    public void SeveralNarrowTallTextFieldsAreBounded()
    {
        AssertBounded("^XA^PW4096^LL2100" + Repeat(NarrowTallField("W"), 6) + "^XZ");
    }

    [Fact]
    public void NarrowTallTextFieldIsRejectedWithTheWorkLimit()
    {
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^PW4096^LL2100" + NarrowTallField("W") + "^XZ"));
        Assert.Equal("MaxWorkUnits", exception.LimitName);
    }

    [Fact]
    public void RecalledCode128FieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^BCN,50,Y^FN1^FS") + Recall(Generate(16000, "0123456789", 5)));
    }

    [Fact]
    public void RecalledInterleaved2Of5FieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^B2N,50,Y^FN1^FS") + Recall(Generate(16000, "0123456789", 5)));
    }

    [Fact]
    public void RecalledBlockTextFieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^FB4000,1000,0,L^A0N,20,20^FN1^FS") + Recall(Generate(16000, "ABCdef 0123456789!@#$%&*()-_=+[]{}<>?/abcXYZ", 2)));
    }

    [Fact]
    public void RecalledPlainTextFieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^A0N,30,30^FN1^FS") + Recall(Generate(16000, "ABCdef 0123456789!@#$%&*()-_=+[]{}<>?/abcXYZ", 2)));
    }

    [Fact]
    public void RecalledSpacedTextFieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^FPH,5^A0N,30,30^FN1^FS") + Recall(Generate(16000, "ABCdef 0123456789!@#$%&*()-_=+[]{}<>?/abcXYZ", 2)));
    }

    [Fact]
    public void RecalledQrCodeFieldsAreBounded()
    {
        AssertBounded(StoredFormat("^FO0,0^BQN,2,2^FN1^FS") + Recall("MA," + Generate(3000, "0123456789", 3)));
    }

    [Fact]
    public void ManyDirectLongTextFieldsAreBounded()
    {
        string text = Generate(16000, "ABCdef 0123456789!@#$%&*()-_=+[]{}<>?/abcXYZ", 2);
        AssertBounded("^XA^PW4096^LL3900" + Repeat("^FO0,0^FPH,5^A0N,30,30^FD" + text + "^FS", 250) + "^XZ");
    }

    [Fact]
    public void CancellationStopsARunningTextRender()
    {
        var options = new RenderOptions { MaxWorkUnits = long.MaxValue / 8, MaxRenderTime = TimeSpan.Zero };
        string zpl = "^XA^PW4096^LL2100" + NarrowTallField("W") + "^XZ";
        using var source = new CancellationTokenSource(300);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>(() => ZplRenderer.RenderPng(zpl, options, source.Token));
        watch.Stop();
        Assert.True(watch.Elapsed < GenerousTimeCeiling, "cancelled render took " + watch.Elapsed.TotalSeconds + " s");
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < AllocationCeilingBytes);
    }

    [Fact]
    public void CancellationFromInsideARunningTextRenderStopsIt()
    {
        var options = new RenderOptions { MaxWorkUnits = long.MaxValue / 8, MaxRenderTime = TimeSpan.Zero };
        string zpl = "^XA^PW4096^LL2100" + NarrowTallField("W") + "^XZ";
        using var source = new CancellationTokenSource();
        var engine = new CancellingTextEngine(source, 2);
        Assert.Throws<OperationCanceledException>(() => ZplRenderer.RenderPng(zpl, options, engine, new FakeBarcodeEngine(), source.Token));
        Assert.True(engine.Cancelled);
    }

    [Fact]
    public void CancellationFromInsideTheRealFillerStopsIt()
    {
        var options = new RenderOptions { MaxWorkUnits = long.MaxValue / 8, MaxRenderTime = TimeSpan.Zero };
        using var source = new CancellationTokenSource();
        var budget = new WorkBudget(long.MaxValue / 8, source.Token);
        var previous = WorkBudget.Enter(budget);
        try
        {
            source.Cancel();
            Assert.Throws<OperationCanceledException>(() => Labelwright.Text.ZplFonts.RenderLine('0', 2000, 1, Repeat("W", 4000)));
        }
        finally
        {
            WorkBudget.Leave(previous);
        }
    }

    [Fact]
    public void RenderTimeLimitStopsALongRender()
    {
        var options = new RenderOptions { MaxWorkUnits = long.MaxValue / 8, MaxRenderTime = TimeSpan.FromMilliseconds(100) };
        string zpl = "^XA^PW4096^LL2100" + NarrowTallField("W") + "^XZ";
        var watch = Stopwatch.StartNew();
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(zpl, options));
        watch.Stop();
        Assert.Equal("MaxRenderTime", exception.LimitName);
        Assert.True(watch.Elapsed < GenerousTimeCeiling);
    }

    [Fact]
    public void RecalledFieldsCountTowardTheFieldLimit()
    {
        var options = new RenderOptions { MaxFieldsPerLabel = 5 };
        string format = "^XA^DFR:T.ZPL^FS" + Repeat("^FO0,0^GB2,2,2^FS", 6) + "^XZ";
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(format + "^XA^XFR:T.ZPL^XZ", options));
        Assert.Equal("MaxFieldsPerLabel", exception.LimitName);
    }

    [Fact]
    public void ControlCharactersInStoredObjectNamesNeverReachWarnings()
    {
        RenderResult result = ZplRenderer.Render("^XA^FO0,0^XGR:\u001b[31mPWNED\u001b]0;title\u0007.GRF^FS^XFR:\u001b[31mGONE\u0007.ZPL^XZ");
        Assert.NotEmpty(result.Warnings);
        foreach (RenderWarning warning in result.Warnings)
        {
            foreach (char c in warning.ToString())
            {
                Assert.False(char.IsControl(c), "warning contains control character U+" + ((int)c).ToString("X4"));
            }
        }
    }

    [Fact]
    public void RenderPngEnforcesTheResultByteLimit()
    {
        var options = new RenderOptions { MaxResultBytes = 100 };
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^PW200^LL200^FO0,0^GB100,100,100^FS^XZ", options));
        Assert.Equal("MaxResultBytes", exception.LimitName);
    }

    [Fact]
    public void CancellationDuringPaintingPropagates()
    {
        Assert.Throws<OperationCanceledException>(() => ZplRenderer.RenderPng("^XA^FO0,0^A0N,20,20^FDtext^FS^XZ", null, new ThrowingTextEngine(new OperationCanceledException()), new FakeBarcodeEngine()));
    }

    [Fact]
    public void OutOfMemoryDuringPaintingPropagates()
    {
        Assert.Throws<OutOfMemoryException>(() => ZplRenderer.RenderPng("^XA^FO0,0^A0N,20,20^FDtext^FS^XZ", null, new ThrowingTextEngine(new OutOfMemoryException()), new FakeBarcodeEngine()));
    }

    [Fact]
    public void LimitExceptionDuringPaintingPropagates()
    {
        Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^FO0,0^A0N,20,20^FDtext^FS^XZ", null, new ThrowingTextEngine(new ZplLimitException("MaxWorkUnits", "limit")), new FakeBarcodeEngine()));
    }

    [Fact]
    public void OrdinaryPaintingFailuresStayContained()
    {
        var images = ZplRenderer.RenderPng("^XA^FO0,0^A0N,20,20^FDtext^FS^XZ", null, new ThrowingTextEngine(new InvalidOperationException()), new FakeBarcodeEngine());
        Assert.Single(images);
    }

    private sealed class CancellingTextEngine : ITextEngine
    {
        private readonly CancellationTokenSource source;
        private readonly int cancelAfterCalls;
        private int calls;

        public CancellingTextEngine(CancellationTokenSource source, int cancelAfterCalls)
        {
            this.source = source;
            this.cancelAfterCalls = cancelAfterCalls;
        }

        public bool Cancelled { get; private set; }

        public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
        {
            return null;
        }

        public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
        {
            if (++calls == cancelAfterCalls)
            {
                Cancelled = true;
                source.Cancel();
            }

            return 10 * text.Length;
        }

        public int NominalBaseline(char fontName, int heightDots, int widthDots)
        {
            return 16;
        }
    }

    private sealed class ThrowingTextEngine : ITextEngine
    {
        private readonly Exception exception;

        public ThrowingTextEngine(Exception exception)
        {
            this.exception = exception;
        }

        public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
        {
            throw exception;
        }

        public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
        {
            return 10 * text.Length;
        }

        public int NominalBaseline(char fontName, int heightDots, int widthDots)
        {
            return 16;
        }
    }
}
