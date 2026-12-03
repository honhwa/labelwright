#nullable enable
using System;
using System.Collections.Generic;

namespace Labelwright.Barcodes;

internal sealed class LinearSymbol
{
    public int[] Runs = Array.Empty<int>();
    public int TotalWidth;
    public string Text = string.Empty;

    public static LinearSymbol Empty()
    {
        return new LinearSymbol();
    }

    public static LinearSymbol FromRuns(List<int> runs, string text)
    {
        long total = 0;
        foreach (int run in runs)
        {
            total += run;
        }

        return new LinearSymbol { Runs = runs.ToArray(), TotalWidth = (int)total, Text = text };
    }
}

internal sealed class MatrixSymbol
{
    public int Size;
    private readonly bool[] modules;

    public MatrixSymbol()
    {
        Size = 0;
        modules = Array.Empty<bool>();
    }

    public MatrixSymbol(int size, bool[] modules)
    {
        if (size < 0 || modules.Length != size * size)
        {
            Size = 0;
            this.modules = Array.Empty<bool>();
            return;
        }

        Size = size;
        this.modules = modules;
    }

    public bool Get(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Size || y >= Size)
        {
            return false;
        }

        return modules[y * Size + x];
    }
}

internal static class BarcodeLimits
{
    public const int MaxInputLength = 4096;
    public const int MinModuleWidth = 1;
    public const int MaxModuleWidth = 20;
    public const double MinRatio = 2.0;
    public const double MaxRatio = 3.0;

    public static int ClampModuleWidth(int moduleWidth)
    {
        if (moduleWidth < MinModuleWidth)
        {
            return MinModuleWidth;
        }

        return moduleWidth > MaxModuleWidth ? MaxModuleWidth : moduleWidth;
    }

    public static double ClampRatio(double ratio)
    {
        if (double.IsNaN(ratio))
        {
            return MaxRatio;
        }

        if (ratio < MinRatio)
        {
            return MinRatio;
        }

        return ratio > MaxRatio ? MaxRatio : ratio;
    }

    public static string ClampInput(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        return input.Length > MaxInputLength ? input.Substring(0, MaxInputLength) : input;
    }

    public static int WideWidth(int narrow, double ratio)
    {
        int wide = (int)Math.Floor(narrow * ratio + 0.5 + 1e-9);
        return wide <= narrow ? narrow + 1 : wide;
    }
}
