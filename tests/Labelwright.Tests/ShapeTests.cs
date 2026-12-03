using Labelwright.Drawing;
using Xunit;

namespace Labelwright.Tests;

public class ShapeTests
{
    private static MonoCanvas Draw(string body, FakeTextEngine? text = null)
    {
        return TestSupport.Render(TestSupport.Label(body, 120, 120), null, text);
    }

    [Fact]
    public void FilledCircleCoversItsDiameter()
    {
        MonoCanvas canvas = Draw("^FO10,10^GC20,20,B^FS");
        TestSupport.AssertBlack(canvas, 20, 20);
        TestSupport.AssertBlack(canvas, 29, 20);
        TestSupport.AssertBlack(canvas, 20, 10);
        TestSupport.AssertWhite(canvas, 30, 20);
        TestSupport.AssertWhite(canvas, 10, 10);
        TestSupport.AssertWhite(canvas, 29, 29);
    }

    [Fact]
    public void CircleOutlineLeavesTheCentreEmpty()
    {
        MonoCanvas canvas = Draw("^FO10,10^GC20,2,B^FS");
        TestSupport.AssertBlack(canvas, 20, 10);
        TestSupport.AssertBlack(canvas, 10, 20);
        TestSupport.AssertWhite(canvas, 20, 20);
        TestSupport.AssertWhite(canvas, 20, 13);
    }

    [Fact]
    public void WhiteCircleErasesBlack()
    {
        MonoCanvas canvas = Draw("^FO0,0^GB60,60,60^FS^FO10,10^GC20,20,W^FS");
        TestSupport.AssertWhite(canvas, 20, 20);
        TestSupport.AssertBlack(canvas, 5, 5);
    }

    [Fact]
    public void EllipseUsesWidthAndHeight()
    {
        MonoCanvas canvas = Draw("^FO10,10^GE40,20,2,B^FS");
        TestSupport.AssertBlack(canvas, 30, 10);
        TestSupport.AssertBlack(canvas, 10, 20);
        TestSupport.AssertWhite(canvas, 30, 20);
        TestSupport.AssertWhite(canvas, 10, 10);
        TestSupport.AssertWhite(canvas, 50, 20);
    }

    [Fact]
    public void RightLeaningDiagonalRunsFromBottomLeftToTopRight()
    {
        MonoCanvas canvas = Draw("^FO0,0^GD50,50,3,B,R^FS");
        TestSupport.AssertBlack(canvas, 49, 0);
        TestSupport.AssertBlack(canvas, 0, 49);
        TestSupport.AssertBlack(canvas, 25, 25);
        TestSupport.AssertWhite(canvas, 10, 25);
        TestSupport.AssertWhite(canvas, 0, 0);
    }

    [Fact]
    public void LeftLeaningDiagonalRunsFromTopLeftToBottomRight()
    {
        MonoCanvas canvas = Draw("^FO0,0^GD50,50,3,B,L^FS");
        TestSupport.AssertBlack(canvas, 0, 0);
        TestSupport.AssertBlack(canvas, 49, 49);
        TestSupport.AssertBlack(canvas, 25, 25);
        TestSupport.AssertWhite(canvas, 49, 0);
    }

    [Fact]
    public void ShallowDiagonalHasNoGaps()
    {
        MonoCanvas canvas = Draw("^FO0,0^GD100,10,2,B,L^FS");
        for (int x = 0; x < 100; x++)
        {
            bool found = false;
            for (int y = 0; y < 10; y++)
            {
                found |= canvas.GetPixel(x, y);
            }

            Assert.True(found, $"column {x} has no pixel");
        }
    }

    [Fact]
    public void ReverseCircleInvertsTheBackground()
    {
        MonoCanvas canvas = Draw("^FO0,0^GB60,60,60^FS^FO10,10^FR^GC20,20,B^FS");
        TestSupport.AssertWhite(canvas, 20, 20);
        TestSupport.AssertBlack(canvas, 40, 40);
    }

    [Fact]
    public void TypesetCircleSitsAboveTheOrigin()
    {
        MonoCanvas canvas = Draw("^FT10,40^GC20,20,B^FS");
        TestSupport.AssertBlack(canvas, 20, 30);
        TestSupport.AssertWhite(canvas, 20, 40);
    }

    [Fact]
    public void HugeShapesAreClampedAndFast()
    {
        MonoCanvas canvas = Draw("^FO-2000,-2000^GC99999999,99999999,B^FS^FO0,0^GE99999999,99999999,5^FS^FO0,0^GD99999999,99999999,5^FS");
        TestSupport.AssertBlack(canvas, 60, 60);
    }

    [Fact]
    public void RegisteredCopyrightAndTrademarkSymbolsRenderThroughTheTextEngine()
    {
        var text = new FakeTextEngine();
        MonoCanvas canvas = Draw("^FO10,10^GSN,20,20^FDA^FS^FO50,10^GSN,20,20^FDB^FS^FO90,10^GSN,20,20^FDC^FS", text);
        Assert.Equal(new[] { "®", "©", "™" }, text.RenderedLines);
        TestSupport.AssertBlack(canvas, 10, 10);
        TestSupport.AssertBlack(canvas, 29, 29);
        TestSupport.AssertBlack(canvas, 50, 10);
    }

    [Fact]
    public void ApprovalSymbolsAreApproximatedWithAWarning()
    {
        var result = ZplRenderer.Render("^XA^PW100^LL100^FO0,0^GSN,20,20^FDD^FS^FO0,30^GSN,20,20^FDZ^FS^XZ", null, new FakeTextEngine(), new FakeBarcodeEngine());
        Assert.Equal(2, result.Warnings.Count);
    }
}
