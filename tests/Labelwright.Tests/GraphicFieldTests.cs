using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class GraphicFieldTests
{
    private static MonoCanvas Draw(string field, RenderOptions? options = null)
    {
        return TestSupport.Render(TestSupport.Label("^FO0,0" + field + "^FS", 64, 32), options);
    }

    [Fact]
    public void PlainHexRows()
    {
        MonoCanvas canvas = Draw("^GFA,4,4,2,FF00FF00");
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 7, 1);
        TestSupport.AssertWhite(canvas, 8, 0);
        TestSupport.AssertWhite(canvas, 0, 2);
    }

    [Fact]
    public void RunLengthLettersRepeatDigits()
    {
        MonoCanvas canvas = Draw("^GFA,8,8,4,NFN0");
        for (int x = 0; x < 32; x++)
        {
            TestSupport.AssertBlack(canvas, x, 0);
            TestSupport.AssertWhite(canvas, x, 1);
        }
    }

    [Fact]
    public void LowercaseCountsAreMultiplesOfTwenty()
    {
        MonoCanvas canvas = Draw("^GFA,20,20,10,gFg0");
        for (int x = 0; x < 64; x++)
        {
            TestSupport.AssertBlack(canvas, x, 0);
            TestSupport.AssertWhite(canvas, x, 1);
        }
    }

    [Fact]
    public void CombinedCountLettersAdd()
    {
        MonoCanvas canvas = Draw("^GFA,11,11,11,gGF");
        for (int x = 0; x < 64; x++)
        {
            TestSupport.AssertBlack(canvas, x, 0);
        }

        TestSupport.AssertWhite(canvas, 0, 1);
    }

    [Fact]
    public void BangFillsRowWithOnesAndCommaWithZeros()
    {
        MonoCanvas canvas = Draw("^GFA,4,4,2,1!,");
        TestSupport.AssertWhite(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 3, 0);
        TestSupport.AssertBlack(canvas, 15, 0);
        for (int x = 0; x < 16; x++)
        {
            TestSupport.AssertWhite(canvas, x, 1);
        }
    }

    [Fact]
    public void ColonRepeatsPreviousRow()
    {
        MonoCanvas canvas = Draw("^GFA,3,3,1,A5::");
        for (int y = 0; y < 3; y++)
        {
            TestSupport.AssertBlack(canvas, 0, y);
            TestSupport.AssertWhite(canvas, 1, y);
            TestSupport.AssertBlack(canvas, 2, y);
            TestSupport.AssertWhite(canvas, 3, y);
        }
    }

    [Fact]
    public void BinaryFormatReadsRawBytes()
    {
        MonoCanvas canvas = Draw("^GFB,2,2,1,ð\u000F");
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertWhite(canvas, 4, 0);
        TestSupport.AssertWhite(canvas, 0, 1);
        TestSupport.AssertBlack(canvas, 7, 1);
    }

    [Fact]
    public void ZlibBase64Payload()
    {
        string encoded = ":Z64:" + Convert.ToBase64String(Deflate(Encoding.ASCII.GetBytes("FF00FF00"))) + ":ABCD";
        MonoCanvas canvas = Draw("^GFA,4,4,2," + encoded);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 7, 1);
        TestSupport.AssertWhite(canvas, 8, 0);
    }

    [Fact]
    public void PlainBase64Payload()
    {
        string encoded = ":B64:" + Convert.ToBase64String(Encoding.ASCII.GetBytes("FF00FF00")) + ":ABCD";
        MonoCanvas canvas = Draw("^GFA,4,4,2," + encoded);
        TestSupport.AssertBlack(canvas, 7, 1);
        TestSupport.AssertWhite(canvas, 8, 1);
    }

    [Fact]
    public void CorruptBase64OrZlibIsIgnored()
    {
        Assert.Equal(0, TestSupport.CountBlack(Draw("^GFA,4,4,2,:Z64:!!!notbase64!!!:0000")));
        Assert.Equal(0, TestSupport.CountBlack(Draw("^GFA,4,4,2,:Z64:" + Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5, 6 }) + ":0000")));
    }

    [Fact]
    public void DecompressionBombIsBoundedByDeclaredSize()
    {
        byte[] bomb = Deflate(new byte[40_000_000]);
        string field = "^GFA,4,4,2,:Z64:" + Convert.ToBase64String(bomb) + ":0000";
        var watch = Stopwatch.StartNew();
        MonoCanvas canvas = Draw(field);
        watch.Stop();
        Assert.Equal(0, TestSupport.CountBlack(canvas));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    [Fact]
    public void RunLengthBombIsBoundedByDeclaredSize()
    {
        string field = "^GFA,4,4,2," + new string('z', 200_000) + "F";
        var watch = Stopwatch.StartNew();
        MonoCanvas canvas = Draw(field);
        watch.Stop();
        Assert.True(TestSupport.CountBlack(canvas) <= 4 * 8 + 1);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), watch.Elapsed.ToString());
    }

    [Fact]
    public void DeclaredSizeIsClampedToConfiguredLimit()
    {
        var options = new RenderOptions { MaxGraphicBytes = 8 };
        string data = new string('F', 400);
        MonoCanvas canvas = Draw("^GFA,100,100,1," + data, options);
        TestSupport.AssertBlack(canvas, 0, 7);
        TestSupport.AssertWhite(canvas, 0, 8);
    }

    [Fact]
    public void HugeDeclaredSizeWithTinyDataDoesNotAllocateHugeBuffers()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        MonoCanvas canvas = Draw("^GFA,2147483647,2147483647,1,FF");
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestSupport.AssertBlack(canvas, 0, 0);
        Assert.True(allocated < 20_000_000, allocated.ToString());
    }

    [Fact]
    public void ZeroOrMissingRowWidthDrawsNothing()
    {
        Assert.Equal(0, TestSupport.CountBlack(Draw("^GFA,4,4,0,FFFFFFFF")));
        Assert.Equal(0, TestSupport.CountBlack(Draw("^GFA,0,0,2,FFFF")));
        Assert.Equal(0, TestSupport.CountBlack(Draw("^GFA")));
    }

    [Fact]
    public void TypesetPlacesGraphicAboveTheBaseline()
    {
        MonoCanvas canvas = TestSupport.Render(TestSupport.Label("^FT0,20^GFA,4,4,2,FF00FF00^FS", 64, 32));
        TestSupport.AssertBlack(canvas, 0, 18);
        TestSupport.AssertBlack(canvas, 0, 19);
        TestSupport.AssertWhite(canvas, 0, 20);
        TestSupport.AssertWhite(canvas, 0, 17);
    }

    private static byte[] Deflate(byte[] data)
    {
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(data, 0, data.Length);
        }

        return buffer.ToArray();
    }
}
