using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class MonoCanvasTests
{
    private static MonoCanvas Create(int width, int height)
    {
        return new MonoCanvas(width, height, new WorkBudget(long.MaxValue / 2));
    }

    [Fact]
    public void SetClearAndXorPixels()
    {
        MonoCanvas canvas = Create(13, 5);
        canvas.SetPixel(12, 4);
        Assert.True(canvas.GetPixel(12, 4));
        canvas.XorPixel(12, 4);
        Assert.False(canvas.GetPixel(12, 4));
        canvas.XorPixel(3, 3);
        Assert.True(canvas.GetPixel(3, 3));
        canvas.ClearPixel(3, 3);
        Assert.False(canvas.GetPixel(3, 3));
    }

    [Fact]
    public void OutOfRangePixelsAreIgnored()
    {
        MonoCanvas canvas = Create(8, 8);
        canvas.SetPixel(-1, 0);
        canvas.SetPixel(0, -1);
        canvas.SetPixel(8, 0);
        canvas.SetPixel(0, 8);
        canvas.Plot(long.MaxValue, long.MinValue, DrawMode.Set);
        Assert.Equal(0, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void FillRectIsClippedAndCoversUnalignedEdges()
    {
        MonoCanvas canvas = Create(20, 10);
        canvas.FillRect(-5, -5, 10, 10, DrawMode.Set);
        Assert.Equal(25, TestSupport.CountBlack(canvas));
        canvas.FillRect(3, 2, 14, 3, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 3, 2);
        TestSupport.AssertBlack(canvas, 16, 4);
        TestSupport.AssertWhite(canvas, 17, 4);
        TestSupport.AssertWhite(canvas, 16, 5);
    }

    [Fact]
    public void FillRectWithinSingleByte()
    {
        MonoCanvas canvas = Create(16, 2);
        canvas.FillRect(2, 0, 3, 1, DrawMode.Set);
        Assert.Equal(3, TestSupport.CountBlack(canvas));
        canvas.FillRect(3, 0, 1, 1, DrawMode.Clear);
        TestSupport.AssertWhite(canvas, 3, 0);
        TestSupport.AssertBlack(canvas, 2, 0);
        TestSupport.AssertBlack(canvas, 4, 0);
    }

    [Fact]
    public void FillRectWithHugeValuesDoesNotOverflow()
    {
        MonoCanvas canvas = Create(16, 16);
        canvas.FillRect(-4_000_000_000, -4_000_000_000, 8_000_000_000, 8_000_000_000, DrawMode.Set);
        Assert.Equal(256, TestSupport.CountBlack(canvas));
        canvas.FillRect(long.MaxValue - 5, long.MaxValue - 5, long.MaxValue, long.MaxValue, DrawMode.Set);
    }

    [Fact]
    public void XorFillTogglesTwice()
    {
        MonoCanvas canvas = Create(24, 4);
        canvas.FillRect(0, 0, 24, 4, DrawMode.Xor);
        Assert.Equal(96, TestSupport.CountBlack(canvas));
        canvas.FillRect(5, 1, 10, 2, DrawMode.Xor);
        Assert.Equal(96 - 20, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void LineDrawsDiagonalAndAxisAligned()
    {
        MonoCanvas canvas = Create(10, 10);
        canvas.Line(0, 0, 9, 9, DrawMode.Set);
        for (int i = 0; i < 10; i++)
        {
            TestSupport.AssertBlack(canvas, i, i);
        }

        canvas.Line(0, 9, 9, 9, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 5, 9);
        canvas.Line(9, 0, 9, 5, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 9, 3);
    }

    [Fact]
    public void LineWithHugeEndpointsIsClippedQuickly()
    {
        MonoCanvas canvas = Create(32, 32);
        canvas.Line(-2_000_000_000, -2_000_000_000, 2_000_000_000, 2_000_000_000, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 16, 16);
        canvas.Line(-5_000_000_000, 7, 5_000_000_000, 9, DrawMode.Set);
        canvas.Line(-100, -100, -50, -50, DrawMode.Set);
    }

    private static MonoMask Asymmetric()
    {
        MonoMask mask = MonoMask.Create(3, 2);
        mask.Set(0, 0);
        mask.Set(1, 0);
        mask.Set(2, 0);
        mask.Set(0, 1);
        return mask;
    }

    [Fact]
    public void BlitWithoutRotation()
    {
        MonoCanvas canvas = Create(10, 10);
        canvas.Blit(Asymmetric(), 4, 5, Rotation.None, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 4, 5);
        TestSupport.AssertBlack(canvas, 6, 5);
        TestSupport.AssertBlack(canvas, 4, 6);
        TestSupport.AssertWhite(canvas, 5, 6);
    }

    [Fact]
    public void BlitClockwise90()
    {
        MonoCanvas canvas = Create(10, 10);
        canvas.Blit(Asymmetric(), 0, 0, Rotation.Clockwise90, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 1, 0);
        TestSupport.AssertBlack(canvas, 1, 1);
        TestSupport.AssertBlack(canvas, 1, 2);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertWhite(canvas, 0, 1);
    }

    [Fact]
    public void BlitRotate180()
    {
        MonoCanvas canvas = Create(10, 10);
        canvas.Blit(Asymmetric(), 0, 0, Rotation.Rotate180, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 0, 1);
        TestSupport.AssertBlack(canvas, 1, 1);
        TestSupport.AssertBlack(canvas, 2, 1);
        TestSupport.AssertBlack(canvas, 2, 0);
        TestSupport.AssertWhite(canvas, 0, 0);
    }

    [Fact]
    public void BlitClockwise270()
    {
        MonoCanvas canvas = Create(10, 10);
        canvas.Blit(Asymmetric(), 0, 0, Rotation.Clockwise270, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 0, 1);
        TestSupport.AssertBlack(canvas, 0, 2);
        TestSupport.AssertBlack(canvas, 1, 2);
        TestSupport.AssertWhite(canvas, 1, 0);
    }

    [Fact]
    public void BlitXorReversesOverExistingPixels()
    {
        MonoCanvas canvas = Create(8, 8);
        canvas.FillRect(0, 0, 8, 8, DrawMode.Set);
        canvas.Blit(Asymmetric(), 0, 0, Rotation.None, DrawMode.Xor);
        TestSupport.AssertWhite(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 1, 1);
        canvas.Blit(Asymmetric(), 0, 0, Rotation.None, DrawMode.Xor);
        TestSupport.AssertBlack(canvas, 0, 0);
    }

    [Fact]
    public void BlitIsClippedAtCanvasEdges()
    {
        MonoCanvas canvas = Create(4, 4);
        canvas.Blit(Asymmetric(), -1, 0, Rotation.None, DrawMode.Set);
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 1, 0);
        canvas.Blit(Asymmetric(), 3, 3, Rotation.Clockwise90, DrawMode.Set);
        canvas.Blit(Asymmetric(), long.MaxValue / 2, long.MinValue / 2, Rotation.Rotate180, DrawMode.Set);
    }

    [Fact]
    public void UnusableMaskIsIgnored()
    {
        MonoCanvas canvas = Create(8, 8);
        canvas.Blit(new MonoMask(100, 100, new byte[2]), 0, 0, Rotation.None, DrawMode.Set);
        Assert.Equal(0, TestSupport.CountBlack(canvas));
    }

    [Fact]
    public void Rotated180MirrorsEveryPixel()
    {
        MonoCanvas canvas = Create(13, 7);
        canvas.SetPixel(0, 0);
        canvas.SetPixel(12, 6);
        canvas.SetPixel(5, 2);
        MonoCanvas rotated = canvas.Rotated180();
        TestSupport.AssertBlack(rotated, 12, 6);
        TestSupport.AssertBlack(rotated, 0, 0);
        TestSupport.AssertBlack(rotated, 7, 4);
        Assert.Equal(3, TestSupport.CountBlack(rotated));
    }

    [Fact]
    public void WorkBudgetStopsRepeatedFills()
    {
        var budget = new WorkBudget(5_000);
        var canvas = new MonoCanvas(100, 100, budget);
        Assert.Throws<ZplLimitException>(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                canvas.FillRect(0, 0, 100, 100, DrawMode.Xor);
            }
        });
    }
}
