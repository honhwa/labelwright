using System;
using System.Collections.Generic;
using System.Linq;
using Labelwright.Drawing;
using Labelwright.Engines;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Labelwright.Tests;

public class BarcodeScanTests
{
    private const int LabelSize = 800;

    internal static MonoCanvas RenderLabel(string body, RenderOptions? options = null)
    {
        string zpl = $"^XA^PW{LabelSize}^LL{LabelSize}^CI28{body}^XZ";
        var canvases = ZplRenderer.RenderCanvases(zpl, options, new FontTextEngine(), new SymbolBarcodeEngine());
        Assert.Single(canvases);
        return canvases[0];
    }

    internal static Result? Scan(MonoCanvas canvas, BarcodeFormat format, bool code39Check = false, string? characterSet = "UTF-8")
    {
        var gray = new byte[canvas.Width * canvas.Height];
        for (int y = 0; y < canvas.Height; y++)
        {
            for (int x = 0; x < canvas.Width; x++)
            {
                gray[(y * canvas.Width) + x] = canvas.GetPixel(x, y) ? (byte)0 : (byte)255;
            }
        }

        var source = new RGBLuminanceSource(gray, canvas.Width, canvas.Height, RGBLuminanceSource.BitmapFormat.Gray8);
        var reader = new BarcodeReaderGeneric { AutoRotate = true };
        reader.Options.TryHarder = true;
        reader.Options.PossibleFormats = new List<BarcodeFormat> { format };
        reader.Options.AssumeCode39CheckDigit = code39Check;
        if (characterSet != null)
        {
            reader.Options.CharacterSet = characterSet;
        }

        return reader.Decode(source);
    }

    private static string Mod10(string digits)
    {
        int sum = 0;
        int weight = 3;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            sum += (digits[i] - '0') * weight;
            weight = 4 - weight;
        }

        return ((10 - (sum % 10)) % 10).ToString();
    }

    public static IEnumerable<object[]> Orientations()
    {
        foreach (char orientation in "NRIB")
        {
            yield return new object[] { orientation };
        }
    }

    public static IEnumerable<object[]> Code128Cases()
    {
        var cases = new (string Data, char Mode, string Expected)[]
        {
            ("ABC123xyz", 'N', "ABC123xyz"),
            ("123456789", 'N', "123456789"),
            ("1234567890", 'N', "1234567890"),
            (">;1002003004", 'N', "1002003004"),
            (">;1002003004005", 'N', "1002003004005"),
            (">:HELLO123", 'N', "HELLO123"),
            (">9ABC", 'N', "ABC"),
            ("1234567890", 'A', "1234567890"),
            ("123456789", 'A', "123456789"),
            ("AB12345678CD", 'A', "AB12345678CD"),
            ("Mixed 42 text 0099", 'A', "Mixed 42 text 0099"),
        };
        foreach (char orientation in "NRIB")
        {
            foreach (var (data, mode, expected) in cases)
            {
                yield return new object[] { orientation, data, mode, expected };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Code128Cases))]
    public void Code128Scans(char orientation, string data, char mode, string expected)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3^BC{orientation},100,N,N,N,{mode}^FD{data}^FS");
        Result? result = Scan(canvas, BarcodeFormat.CODE_128);
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Code128WithInterpretationLineScans(char orientation)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3^BC{orientation},100,Y,N^FDSHIP-0042^FS");
        Result? result = Scan(canvas, BarcodeFormat.CODE_128);
        Assert.NotNull(result);
        Assert.Equal("SHIP-0042", result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Code39Scans(char orientation)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3,3^B3{orientation},N,100,N,N^FDABC-123 $/+%^FS");
        Result? result = Scan(canvas, BarcodeFormat.CODE_39);
        Assert.NotNull(result);
        Assert.Equal("ABC-123 $/+%", result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Code39WithMod43CheckScans(char orientation)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3,3^B3{orientation},Y,100,N,N^FDABC-123^FS");
        Result? result = Scan(canvas, BarcodeFormat.CODE_39, code39Check: true);
        Assert.NotNull(result);
        Assert.Equal("ABC-123", result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Interleaved2of5Scans(char orientation)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3,3^B2{orientation},100,N,N,N^FD1234567890^FS");
        Result? result = Scan(canvas, BarcodeFormat.ITF);
        Assert.NotNull(result);
        Assert.Equal("1234567890", result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Interleaved2of5OddLengthGetsALeadingZero(char orientation)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3,3^B2{orientation},100,N,N,N^FD12345^FS");
        Result? result = Scan(canvas, BarcodeFormat.ITF);
        Assert.NotNull(result);
        Assert.Equal("012345", result!.Text);
    }

    [Theory]
    [MemberData(nameof(Orientations))]
    public void Interleaved2of5WithMod10AppendsTheCheckDigit(char orientation)
    {
        const string data = "123456789";
        MonoCanvas canvas = RenderLabel($"^FO100,100^BY3,3^B2{orientation},100,N,N,Y^FD{data}^FS");
        Result? result = Scan(canvas, BarcodeFormat.ITF);
        Assert.NotNull(result);
        Assert.Equal(data + Mod10(data), result!.Text);
    }

    public static IEnumerable<object[]> QrCases()
    {
        var payloads = new (string Data, string Expected)[]
        {
            ("QA,hello", "hello"),
            ("HA,https://example.com/track?id=1234567890&lang=tr", "https://example.com/track?id=1234567890&lang=tr"),
            ("MA,0123456789012345678901234567890123456789", "0123456789012345678901234567890123456789"),
            ("LA,HELLO WORLD 123 $%*+-./:", "HELLO WORLD 123 $%*+-./:"),
            ("QA,\u0130stanbul \u015Fi\u015Fli \u00E7a\u011Fr\u0131 \u00F6\u011Fle \u00FC\u00DC \u011E", "\u0130stanbul \u015Fi\u015Fli \u00E7a\u011Fr\u0131 \u00F6\u011Fle \u00FC\u00DC \u011E"),
            ("HM,N0123456789", "0123456789"),
            ("QM,B0005hello", "hello"),
            ("LM,AABC123", "ABC123"),
        };
        foreach (char orientation in "NRIB")
        {
            foreach (int magnification in new[] { 2, 3, 5, 10 })
            {
                foreach (var (data, expected) in payloads)
                {
                    if (magnification == 10 && data.Length > 40)
                    {
                        continue;
                    }

                    yield return new object[] { orientation, magnification, data, expected };
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(QrCases))]
    public void QrCodeScans(char orientation, int magnification, string data, string expected)
    {
        MonoCanvas canvas = RenderLabel($"^FO100,100^BQ{orientation},2,{magnification}^FD{data}^FS");
        Result? result = Scan(canvas, BarcodeFormat.QR_CODE);
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Text);
    }

    [Theory]
    [InlineData('H')]
    [InlineData('Q')]
    [InlineData('M')]
    [InlineData('L')]
    public void QrCodeScansAtEveryErrorCorrectionLevel(char level)
    {
        string payload = string.Concat(Enumerable.Repeat("Labelwright ZPL renderer ", 8)).TrimEnd();
        MonoCanvas canvas = RenderLabel($"^FO100,100^BQN,2,4^FD{level}A,{payload}^FS");
        Result? result = Scan(canvas, BarcodeFormat.QR_CODE);
        Assert.NotNull(result);
        Assert.Equal(payload, result!.Text);
    }

    [Fact]
    public void QrCodeWithoutCharacterSetHintDecodesTurkishText()
    {
        const string payload = "\u0130\u011E\u015E \u0131\u00E7\u00F6\u00FC";
        MonoCanvas canvas = RenderLabel($"^FO100,100^BQN,2,5^FDQA,{payload}^FS");
        Result? result = Scan(canvas, BarcodeFormat.QR_CODE, characterSet: null);
        Assert.NotNull(result);
        Assert.Equal(payload, result!.Text);
    }

    [Fact]
    public void QrCodeScansWithTheDefaultMagnification()
    {
        MonoCanvas canvas = RenderLabel("^FO100,100^BQN,2^FDQA,default magnification^FS", new RenderOptions { Dpmm = 24 });
        Result? result = Scan(canvas, BarcodeFormat.QR_CODE);
        Assert.NotNull(result);
        Assert.Equal("default magnification", result!.Text);
    }

    [Fact]
    public void BlankLabelAndCorruptedSymbolDoNotScan()
    {
        Assert.Null(Scan(RenderLabel(string.Empty), BarcodeFormat.QR_CODE));
        Assert.Null(Scan(RenderLabel(string.Empty), BarcodeFormat.CODE_128));

        MonoCanvas canvas = RenderLabel("^FO100,100^BQN,2,5^FDQA,corrupt me^FS");
        Assert.NotNull(Scan(canvas, BarcodeFormat.QR_CODE));
        canvas.FillRect(100, 110, 200, 40, DrawMode.Xor);
        canvas.FillRect(100, 190, 200, 40, DrawMode.Xor);
        Result? damaged = Scan(canvas, BarcodeFormat.QR_CODE);
        Assert.True(damaged == null || damaged.Text != "corrupt me");
    }
}
