using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Labelwright;

namespace Labelwright.Cli;

internal static class Program
{
    private const string Usage = "usage: labelwright <input.zpl> <output-prefix> [--dpmm N] [--width N] [--height N]";

    private static int Main(string[] args)
    {
        if (!TryParse(args, out string inputPath, out string prefix, out RenderOptions options))
        {
            Console.Error.WriteLine(Usage);
            return 64;
        }

        try
        {
            string zpl = File.ReadAllText(inputPath);
            RenderResult result = ZplRenderer.Render(zpl, options);
            for (int i = 0; i < result.Labels.Count; i++)
            {
                string path = string.Create(CultureInfo.InvariantCulture, $"{prefix}-{i + 1}.png");
                using FileStream stream = File.Create(path);
                result.Labels[i].WritePng(stream);
                Console.WriteLine(path);
            }

            foreach (RenderWarning warning in result.Warnings)
            {
                Console.Error.WriteLine("warning: " + SanitizeForTerminal(warning.ToString()));
            }

            return 0;
        }
        catch (ZplLimitException exception)
        {
            Console.Error.WriteLine($"limit exceeded ({exception.LimitName}): {exception.Message}");
            return 2;
        }
        catch (IOException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        catch (UnauthorizedAccessException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static string SanitizeForTerminal(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (char c in text)
        {
            builder.Append(char.IsControl(c) ? '?' : c);
        }

        return builder.ToString();
    }

    private static bool TryParse(string[] args, out string inputPath, out string prefix, out RenderOptions options)
    {
        inputPath = string.Empty;
        prefix = string.Empty;
        options = new RenderOptions();
        var positional = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            string argument = args[i];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(argument);
                continue;
            }

            if (i + 1 >= args.Length || !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            {
                return false;
            }

            i++;
            switch (argument)
            {
                case "--dpmm":
                    options.Dpmm = value;
                    break;
                case "--width":
                    options.WidthDots = value;
                    break;
                case "--height":
                    options.HeightDots = value;
                    break;
                default:
                    return false;
            }
        }

        if (positional.Count != 2)
        {
            return false;
        }

        inputPath = positional[0];
        prefix = positional[1];
        return true;
    }
}
