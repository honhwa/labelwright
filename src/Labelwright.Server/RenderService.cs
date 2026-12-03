using System;
using System.Threading;
using Labelwright;

namespace Server;

public interface IRenderEngine
{
    RenderResult Render(string zpl, RenderOptions options, CancellationToken cancellationToken);
}

internal sealed class DefaultRenderEngine : IRenderEngine
{
    public RenderResult Render(string zpl, RenderOptions options, CancellationToken cancellationToken)
    {
        return ZplRenderer.Render(zpl, options, cancellationToken);
    }
}

internal static class RenderOptionsFactory
{
    public static RenderOptions Create(ServerSettings settings, RenderParameters parameters)
    {
        var options = new RenderOptions
        {
            Dpmm = parameters.Dpmm,
            MaxWidthDots = settings.MaxWidthDots,
            MaxHeightDots = settings.MaxHeightDots,
            MaxTotalPixels = settings.MaxTotalPixels,
            MaxLabels = settings.MaxLabels,
            MaxInputLength = settings.MaxBodyBytes,
            MaxFieldsPerLabel = 5000,
            MaxFieldDataLength = 16 * 1024,
            MaxGraphicBytes = 2 * 1024 * 1024,
            MaxWorkUnits = 150_000_000,
            MaxWarnings = 200,
            MaxStoredFormats = 64,
            MaxStoredFormatBytes = 512 * 1024,
            MaxStoredGraphics = 32,
            MaxStoredGraphicBytes = 4 * 1024 * 1024,
            MaxFieldVariables = 1000,
            MaxResultBytes = 48L * 1024 * 1024,
        };

        if (!parameters.HasSize)
        {
            return options;
        }

        switch (parameters.Unit)
        {
            case LabelUnit.Inches:
                options.SetLabelSizeInches(parameters.Width, parameters.Height);
                break;
            case LabelUnit.Millimetres:
                options.SetLabelSizeMillimetres(parameters.Width, parameters.Height);
                break;
            default:
                options.SetLabelSizeDots((int)Math.Min(parameters.Width, int.MaxValue), (int)Math.Min(parameters.Height, int.MaxValue));
                break;
        }

        return options;
    }
}
