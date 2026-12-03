using System;
using System.Globalization;

namespace Server;

internal enum LabelUnit
{
    Dots,
    Millimetres,
    Inches,
}

internal sealed class RenderParameters
{
    public int Dpmm { get; init; } = 8;

    public bool HasSize { get; init; }

    public double Width { get; init; }

    public double Height { get; init; }

    public LabelUnit Unit { get; init; } = LabelUnit.Dots;

    public int Index { get; init; }
}

internal static class RenderParameterParser
{
    private static readonly int[] AllowedDensities = { 6, 8, 12, 24 };

    public static bool TryParse(string? dpmm, string? width, string? height, string? unit, string? index, int maxIndex, out RenderParameters parameters, out string error)
    {
        parameters = new RenderParameters();
        error = string.Empty;

        int density = 8;
        if (!string.IsNullOrWhiteSpace(dpmm))
        {
            string digits = dpmm.Trim();
            if (digits.EndsWith("dpmm", StringComparison.OrdinalIgnoreCase))
            {
                digits = digits.Substring(0, digits.Length - 4);
            }

            if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out density) || Array.IndexOf(AllowedDensities, density) < 0)
            {
                error = "dpmm must be one of 6, 8, 12 or 24";
                return false;
            }
        }

        int labelIndex = 0;
        if (!string.IsNullOrWhiteSpace(index) && (!int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out labelIndex) || labelIndex > maxIndex))
        {
            error = "index must be a non-negative number below " + (maxIndex + 1).ToString(CultureInfo.InvariantCulture);
            return false;
        }

        bool hasWidth = !string.IsNullOrWhiteSpace(width);
        bool hasHeight = !string.IsNullOrWhiteSpace(height);
        if (hasWidth != hasHeight)
        {
            error = "width and height must be given together";
            return false;
        }

        if (!hasWidth)
        {
            parameters = new RenderParameters { Dpmm = density, Index = labelIndex };
            return true;
        }

        LabelUnit defaultUnit = LabelUnit.Dots;
        if (!string.IsNullOrWhiteSpace(unit) && !TryUnit(unit.Trim(), out defaultUnit))
        {
            error = "unit must be dots, mm or in";
            return false;
        }

        if (!TryMeasure(width!, defaultUnit, out double widthValue, out LabelUnit widthUnit) || !TryMeasure(height!, defaultUnit, out double heightValue, out LabelUnit heightUnit))
        {
            error = "width and height must be positive numbers with an optional mm, in or dots suffix";
            return false;
        }

        if (widthUnit != heightUnit)
        {
            error = "width and height must use the same unit";
            return false;
        }

        parameters = new RenderParameters { Dpmm = density, HasSize = true, Width = widthValue, Height = heightValue, Unit = widthUnit, Index = labelIndex };
        return true;
    }

    public static bool TryParseLabelarySize(string size, out double width, out double height)
    {
        width = 0;
        height = 0;
        int separator = size.IndexOfAny(new[] { 'x', 'X' });
        if (separator <= 0 || separator >= size.Length - 1)
        {
            return false;
        }

        return TryNumber(size.AsSpan(0, separator), out width) && TryNumber(size.AsSpan(separator + 1), out height);
    }

    private static bool TryUnit(string text, out LabelUnit unit)
    {
        switch (text.ToLowerInvariant())
        {
            case "dots":
            case "dot":
            case "px":
                unit = LabelUnit.Dots;
                return true;
            case "mm":
                unit = LabelUnit.Millimetres;
                return true;
            case "in":
            case "inch":
            case "inches":
                unit = LabelUnit.Inches;
                return true;
            default:
                unit = LabelUnit.Dots;
                return false;
        }
    }

    private static bool TryMeasure(string text, LabelUnit defaultUnit, out double value, out LabelUnit unit)
    {
        string trimmed = text.Trim();
        int end = trimmed.Length;
        while (end > 0 && char.IsAsciiLetter(trimmed[end - 1]))
        {
            end--;
        }

        unit = defaultUnit;
        if (end < trimmed.Length && !TryUnit(trimmed.Substring(end), out unit))
        {
            value = 0;
            return false;
        }

        return TryNumber(trimmed.AsSpan(0, end), out value);
    }

    private static bool TryNumber(ReadOnlySpan<char> text, out double value)
    {
        return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value > 0 && double.IsFinite(value);
    }
}
