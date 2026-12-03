using System;
using System.Diagnostics;
using System.Text;
using Xunit;

namespace Labelwright.Tests;

public class LimitTests
{
    [Fact]
    public void InputLongerThanLimitIsRejected()
    {
        var options = new RenderOptions { MaxInputLength = 100 };
        ZplRenderer.RenderPng(new string(' ', 100), options);
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(new string(' ', 101), options));
        Assert.Equal("MaxInputLength", exception.LimitName);
    }

    [Fact]
    public void TooManyLabelsAreRejected()
    {
        var options = new RenderOptions { MaxLabels = 2 };
        string label = "^XA^PW8^LL8^XZ";
        Assert.Equal(2, ZplRenderer.RenderPng(label + label, options).Count);
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(label + label + label, options));
        Assert.Equal("MaxLabels", exception.LimitName);
    }

    [Fact]
    public void ManyEmptyLabelStartsAreRejectedQuickly()
    {
        var watch = Stopwatch.StartNew();
        Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(new StringBuilder().Insert(0, "^XA", 1_000_000).ToString()));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void TooManyFieldsAreRejected()
    {
        var options = new RenderOptions { MaxFieldsPerLabel = 3 };
        string box = "^FO0,0^GB2,2,2^FS";
        ZplRenderer.RenderPng("^XA" + box + box + box + "^XZ", options);
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA" + box + box + box + box + "^XZ", options));
        Assert.Equal("MaxFieldsPerLabel", exception.LimitName);
    }

    [Fact]
    public void OverlongFieldDataIsRejected()
    {
        var options = new RenderOptions { MaxFieldDataLength = 10 };
        ZplRenderer.RenderPng("^XA^FO0,0^FD0123456789^FS^XZ", options);
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^FO0,0^FD01234567890^FS^XZ", options));
        Assert.Equal("MaxFieldDataLength", exception.LimitName);
    }

    [Fact]
    public void OversizedCanvasIsRejectedWithoutAllocating()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^PW4000^LL8000^XZ"));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal("MaxTotalPixels", exception.LimitName);
        Assert.True(allocated < 5_000_000, allocated.ToString());
    }

    [Fact]
    public void ConfiguredPixelLimitIsHonoured()
    {
        var options = new RenderOptions { MaxTotalPixels = 1000 };
        Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng("^XA^PW40^LL40^XZ", options));
        Assert.Single(ZplRenderer.RenderPng("^XA^PW30^LL30^XZ", options));
    }

    [Fact]
    public void WorkBudgetStopsRepeatedFullLabelBoxes()
    {
        var options = new RenderOptions { MaxWorkUnits = 1_000_000 };
        var builder = new StringBuilder("^XA");
        for (int i = 0; i < 2_000; i++)
        {
            builder.Append("^FO0,0^FR^GB812,1218,812^FS");
        }

        builder.Append("^XZ");
        var exception = Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(builder.ToString(), options));
        Assert.Equal("MaxWorkUnits", exception.LimitName);
    }

    [Fact]
    public void WorkBudgetStopsRepeatedRoundedBoxes()
    {
        var options = new RenderOptions { MaxWorkUnits = 5_000_000, MaxFieldsPerLabel = 100_000 };
        var builder = new StringBuilder("^XA");
        for (int i = 0; i < 20_000; i++)
        {
            builder.Append("^FO0,0^GB812,1218,10,B,8^FS");
        }

        builder.Append("^XZ");
        var watch = Stopwatch.StartNew();
        Assert.Throws<ZplLimitException>(() => ZplRenderer.RenderPng(builder.ToString(), options));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
    }

    [Fact]
    public void HugeBoxesAreClippedAndFast()
    {
        var watch = Stopwatch.StartNew();
        var canvas = TestSupport.Render("^XA^PW50^LL50^FO0,0^GB2000000000,2000000000,2000000000^FS^FO0,0^GB2000000000,2000000000,5,B,8^FS^FO-1000000,-1000000^GB2000000000,2000000000,5^FS^XZ");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        TestSupport.AssertBlack(canvas, 25, 25);
    }

    [Fact]
    public void HugeNumbersInEveryCommandAreHarmless()
    {
        string huge = "99999999999999999999999999";
        string zpl = $"^XA^PW{huge}^LL10^LH{huge},{huge}^LS{huge}^FO{huge},{huge}^GB{huge},{huge},{huge},B,{huge}^FS^FT-{huge},-{huge}^A0N,{huge},{huge}^FB{huge},{huge},{huge},J,{huge}^FDtext^FS^BY{huge},{huge},{huge}^FO1,1^BCN,{huge},Y,Y^FD1^FS^FO1,1^BQN,{huge},{huge}^FDQA,1^FS^XZ";
        ZplRenderer.RenderPng(zpl, new RenderOptions { MaxWorkUnits = 50_000_000 });
    }

    [Fact]
    public void NegativeAndZeroOptionsAreNormalised()
    {
        var options = new RenderOptions
        {
            Dpmm = -3,
            WidthDots = -5,
            HeightDots = 0,
            MaxWidthDots = -1,
            MaxHeightDots = 0,
            MaxTotalPixels = -1,
            MaxLabels = 0,
            MaxFieldsPerLabel = -1,
            MaxFieldDataLength = -1,
            MaxGraphicBytes = -1,
        };

        DecodedPng decoded = PngReader.Decode(ZplRenderer.RenderPng("^XA^XZ", options)[0]);
        Assert.Equal(1, decoded.Width);
        Assert.Equal(1, decoded.Height);
    }

    [Fact]
    public void RenderingTwiceGivesIdenticalBytes()
    {
        const string zpl = "^XA^FO10,10^GB100,50,3^FS^FO20,80^A0N,30,30^FDHello^FS^FO20,150^BCN,60^FD12345^FS^XZ";
        var first = ZplRenderer.RenderPng(zpl);
        var second = ZplRenderer.RenderPng(zpl);
        Assert.Equal(first[0], second[0]);
    }
}
