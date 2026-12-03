using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Barcodes;
using Labelwright.Engines;
using Labelwright.Text.Encodings;

namespace Labelwright.Tests;

internal sealed class FakeTextEngine : ITextEngine
{
    public List<string> RenderedLines { get; } = new List<string>();

    public List<(char Font, int Height, int Width)> RenderedFonts { get; } = new List<(char, int, int)>();

    public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        RenderedLines.Add(text.ToString());
        RenderedFonts.Add((fontName, heightDots, widthDots));
        int width = MeasureLine(fontName, heightDots, widthDots, text);
        if (width == 0)
        {
            return null;
        }

        var mask = MonoMask.Create(width, heightDots, (heightDots * 4) / 5);
        mask.FillRect(0, 0, width, heightDots);
        return mask;
    }

    public int NominalBaseline(char fontName, int heightDots, int widthDots)
    {
        return (heightDots * 4) / 5;
    }

    public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        int cell = widthDots > 0 ? widthDots : Math.Max(1, heightDots / 2);
        return cell * text.Length;
    }
}

internal sealed class FakeBarcodeEngine : IBarcodeEngine
{
    public string? LastData { get; private set; }

    public char LastMode { get; private set; }

    public bool LastCheck { get; private set; }

    public int LastModuleWidth { get; private set; }

    public double LastRatio { get; private set; }

    public int LastModel { get; private set; }

    public BarcodeResult Encode(BarcodeRequest request)
    {
        LastData = request.Data;
        LastModuleWidth = request.ModuleWidth;
        switch (request.Symbology)
        {
            case BarcodeSymbology.Code128:
                LastMode = request.Mode;
                return BarcodeResult.From(Bars(request.Data, request.ModuleWidth));
            case BarcodeSymbology.Code39:
            case BarcodeSymbology.Interleaved2of5:
                LastCheck = request.CheckDigit;
                LastRatio = request.Ratio;
                return BarcodeResult.From(Bars(request.Data, request.ModuleWidth));
            case BarcodeSymbology.QrCode:
                LastModel = request.Model;
                return BarcodeResult.From(new MatrixSymbol(3, new[] { true, false, true, false, true, false, true, false, true }));
            default:
                return BarcodeResult.NotSupported("not faked");
        }
    }

    private static LinearSymbol Bars(string data, int moduleWidth)
    {
        int[] runs = { moduleWidth, moduleWidth, 2 * moduleWidth, 2 * moduleWidth };
        return new LinearSymbol { Runs = runs, TotalWidth = 6 * moduleWidth, Text = data };
    }
}

internal sealed class HostileEngine : ITextEngine, IBarcodeEngine
{
    public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        throw new InvalidOperationException("hostile text engine");
    }

    public int NominalBaseline(char fontName, int heightDots, int widthDots)
    {
        return (heightDots * 4) / 5;
    }

    public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return 10;
    }

    public BarcodeResult Encode(BarcodeRequest request)
    {
        switch (request.Symbology)
        {
            case BarcodeSymbology.Code128:
                throw new FormatException("hostile");
            case BarcodeSymbology.Code39:
                return BarcodeResult.From(new LinearSymbol { Runs = new[] { int.MaxValue, int.MaxValue, -5 }, TotalWidth = int.MaxValue, Text = "x" });
            case BarcodeSymbology.QrCode:
                return BarcodeResult.From(new MatrixSymbol(int.MaxValue, Array.Empty<bool>()));
            default:
                return BarcodeResult.Empty();
        }
    }
}

internal sealed class HookTextEngine : ITextEngine
{
    private readonly FakeTextEngine inner = new FakeTextEngine();

    public List<string> RenderedLines => inner.RenderedLines;

    public List<(char Font, int Height, int Width)> RenderedFonts => inner.RenderedFonts;

    public Dictionary<string, char> Fonts { get; } = new Dictionary<string, char>();

    public string DecodedWith { get; private set; } = string.Empty;

    public int LastCodePage { get; private set; } = -1;

    public Func<int, string?>? CodePageDecoder { get; set; }

    public bool ExtendedFonts { get; set; }

    public MonoMask? RenderLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return inner.RenderLine(fontName, heightDots, widthDots, text);
    }

    public int MeasureLine(char fontName, int heightDots, int widthDots, ReadOnlySpan<char> text)
    {
        return inner.MeasureLine(fontName, heightDots, widthDots, text);
    }

    public int NominalBaseline(char fontName, int heightDots, int widthDots)
    {
        return inner.NominalBaseline(fontName, heightDots, widthDots);
    }

    public bool SupportsFont(char fontName)
    {
        return (fontName >= 'A' && fontName <= 'H') || fontName == '0' || (ExtendedFonts && fontName >= 'P' && fontName <= 'V');
    }

    public bool TryResolveFont(string reference, out char fontName)
    {
        return Fonts.TryGetValue(reference, out fontName);
    }

    public bool TryDecodeCodePage(int codePage, ReadOnlySpan<byte> bytes, ByteRemap? remap, out string text)
    {
        LastCodePage = codePage;
        string? decoded = CodePageDecoder?.Invoke(codePage);
        text = decoded ?? string.Empty;
        return decoded != null;
    }
}

internal sealed class RecordingBarcodeEngine : IBarcodeEngine
{
    public List<BarcodeRequest> Requests { get; } = new List<BarcodeRequest>();

    public Func<BarcodeRequest, BarcodeResult>? Responder { get; set; }

    public BarcodeResult Encode(BarcodeRequest request)
    {
        Requests.Add(request);
        return Responder != null ? Responder(request) : BarcodeResult.NotSupported("recorded only");
    }
}
