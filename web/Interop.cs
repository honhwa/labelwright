using System;
using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Labelwright;

namespace Demo;

public static partial class Interop
{
    private static RenderResult? last;
    private static int lastDpmm = 8;
    private static string limitMessage = string.Empty;

    [JSExport]
    internal static string ProductName()
    {
        foreach (AssemblyMetadataAttribute attribute in typeof(Interop).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (attribute.Key == "ProductName" && !string.IsNullOrEmpty(attribute.Value))
            {
                return attribute.Value;
            }
        }

        return string.Empty;
    }

    [JSExport]
    internal static int Render(string zpl, int dpmm, double width, double height, string unit)
    {
        var options = new RenderOptions
        {
            Dpmm = dpmm,
            MaxWidthDots = 4096,
            MaxHeightDots = 8192,
            MaxTotalPixels = 16_000_000,
            MaxLabels = 20,
            MaxInputLength = 262_144,
            MaxWorkUnits = 120_000_000,
            MaxResultBytes = 64L * 1024 * 1024,
        };

        if (width > 0 && height > 0)
        {
            switch (unit)
            {
                case "mm":
                    options.SetLabelSizeMillimetres(width, height);
                    break;
                case "dots":
                    options.SetLabelSizeDots((int)Math.Min(width, 100_000), (int)Math.Min(height, 100_000));
                    break;
                default:
                    options.SetLabelSizeInches(width, height);
                    break;
            }
        }

        try
        {
            limitMessage = string.Empty;
            lastDpmm = Math.Clamp(dpmm, 1, 48);
            last = ZplRenderer.Render(zpl, options);
            return last.Labels.Count;
        }
        catch (ZplLimitException exception)
        {
            last = null;
            limitMessage = exception.Message;
            return 0;
        }
    }

    [JSExport]
    internal static byte[] GetPng(int index)
    {
        if (last == null || index < 0 || index >= last.Labels.Count)
        {
            return Array.Empty<byte>();
        }

        return last.Labels[index].ToPng();
    }

    [JSExport]
    internal static byte[] GetPdf(int rotationDegrees)
    {
        if (last == null || last.Labels.Count == 0)
        {
            return Array.Empty<byte>();
        }

        return PdfExporter.Export(last.Labels, lastDpmm, rotationDegrees);
    }

    [JSExport]
    internal static string GetWarnings()
    {
        var builder = new StringBuilder();
        if (limitMessage.Length > 0)
        {
            builder.Append("LimitedOutput\t\t0\t").Append(limitMessage).Append('\n');
        }

        if (last == null)
        {
            return builder.ToString();
        }

        foreach (RenderWarning warning in last.Warnings)
        {
            builder.Append(warning.Kind).Append('\t').Append(warning.Command).Append('\t').Append(warning.Position).Append('\t').Append(warning.Message.Replace('\n', ' ').Replace('\t', ' ')).Append('\n');
        }

        return builder.ToString();
    }
}
