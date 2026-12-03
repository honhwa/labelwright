using System;
using System.Collections.Generic;
using System.Threading;
using Labelwright.Drawing;
using Labelwright.Engines;
using Labelwright.Zpl;

namespace Labelwright;

public static class ZplRenderer
{
    private static readonly IBarcodeEngine DefaultBarcodeEngine = new SymbolBarcodeEngine();

    public static IReadOnlyList<byte[]> RenderPng(string zpl, RenderOptions? options = null)
    {
        return RenderPng(zpl, options, null, DefaultBarcodeEngine);
    }

    public static IReadOnlyList<byte[]> RenderPng(string zpl, RenderOptions? options, CancellationToken cancellationToken)
    {
        return RenderPng(zpl, options, null, DefaultBarcodeEngine, cancellationToken);
    }

    public static RenderResult Render(string zpl, RenderOptions? options = null)
    {
        return Render(zpl, options, null, DefaultBarcodeEngine);
    }

    public static RenderResult Render(string zpl, RenderOptions? options, CancellationToken cancellationToken)
    {
        return Render(zpl, options, null, DefaultBarcodeEngine, cancellationToken);
    }

    internal static IReadOnlyList<byte[]> RenderPng(string zpl, RenderOptions? options, ITextEngine? textEngine, IBarcodeEngine barcodeEngine, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zpl);
        RenderOptions effective = (options ?? new RenderOptions()).Normalized();
        var budget = new WorkBudget(effective.MaxWorkUnits, cancellationToken, effective.MaxRenderTime);
        var images = new List<byte[]>();
        long retainedPng = 0;
        var interpreter = new LabelInterpreter(effective, textEngine ?? new FontTextEngine(effective.UserFonts), barcodeEngine, budget);
        interpreter.Run(zpl, canvas =>
        {
            budget.Spend(canvas.Bits.Length);
            byte[] png = PngEncoder.Encode(canvas, effective.Dpmm);
            retainedPng += png.Length;
            if (retainedPng > effective.MaxResultBytes)
            {
                throw new ZplLimitException("MaxResultBytes", "The rendered labels exceed the memory the result may hold.");
            }

            images.Add(png);
        });
        return images;
    }

    internal static RenderResult Render(string zpl, RenderOptions? options, ITextEngine? textEngine, IBarcodeEngine barcodeEngine, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zpl);
        RenderOptions effective = (options ?? new RenderOptions()).Normalized();
        var budget = new WorkBudget(effective.MaxWorkUnits, cancellationToken, effective.MaxRenderTime);
        var images = new List<LabelImage>();
        long retained = 0;
        var interpreter = new LabelInterpreter(effective, textEngine ?? new FontTextEngine(effective.UserFonts), barcodeEngine, budget);
        interpreter.Run(zpl, canvas =>
        {
            retained += canvas.Bits.Length;
            if (retained > effective.MaxResultBytes)
            {
                throw new ZplLimitException("MaxResultBytes", "The rendered labels exceed the memory the result may hold.");
            }

            images.Add(new LabelImage(canvas.Width, canvas.Height, canvas.Bits, effective.Dpmm));
        });
        return new RenderResult(images, interpreter.Warnings);
    }

    internal static IReadOnlyList<MonoCanvas> RenderCanvases(string zpl, RenderOptions? options, ITextEngine? textEngine, IBarcodeEngine barcodeEngine, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zpl);
        RenderOptions effective = (options ?? new RenderOptions()).Normalized();
        var budget = new WorkBudget(effective.MaxWorkUnits, cancellationToken, effective.MaxRenderTime);
        var canvases = new List<MonoCanvas>();
        var interpreter = new LabelInterpreter(effective, textEngine ?? new FontTextEngine(effective.UserFonts), barcodeEngine, budget);
        interpreter.Run(zpl, canvases.Add);
        return canvases;
    }
}
