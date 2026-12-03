using System.Collections.Generic;
using Labelwright.Drawing;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Labelwright.Tests;

public class LabelScanTests
{
    public static IEnumerable<object[]> Cases()
    {
        var cases = new (string Name, string Command, BarcodeFormat Format, string Data, string Expected)[]
        {
            ("ean13", "^BY3^BE{o},100,Y,N", BarcodeFormat.EAN_13, "400638133393", "4006381333931"),
            ("ean13NoText", "^BY3^BE{o},100,N,N", BarcodeFormat.EAN_13, "590123412345", "5901234123457"),
            ("ean8", "^BY3^B8{o},100,Y,N", BarcodeFormat.EAN_8, "1234567", "12345670"),
            ("upcA", "^BY3^BU{o},100,Y,N,Y", BarcodeFormat.UPC_A, "03600029145", "036000291452"),
            ("upcE", "^BY3^B9{o},100,Y,N,Y", BarcodeFormat.UPC_E, "0123456", "01234565"),
            ("code93", "^BY3^BA{o},100,N,N,N", BarcodeFormat.CODE_93, "CODE93 TEST", "CODE93 TEST"),
            ("codabar", "^BY3,3^BK{o},N,100,N,N,A,B", BarcodeFormat.CODABAR, "1234567", "1234567"),
            ("msi", "^BY3,3^BM{o},A,100,N,N,N", BarcodeFormat.MSI, "12345678", "12345678"),
            ("dataMatrix", "^BX{o},6,200", BarcodeFormat.DATA_MATRIX, "HELLO DATA MATRIX 123", "HELLO DATA MATRIX 123"),
            ("pdf417", "^BY3^B7{o},12,2", BarcodeFormat.PDF_417, "PDF417 label payload 0123456789", "PDF417 label payload 0123456789"),
            ("aztec", "^B0{o},6", BarcodeFormat.AZTEC, "Aztec label payload 42", "Aztec label payload 42"),
        };
        foreach (char orientation in "NRIB")
        {
            foreach (var (name, command, format, data, expected) in cases)
            {
                yield return new object[] { name, orientation, command, format, data, expected };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void FullLabelScans(string name, char orientation, string command, BarcodeFormat format, string data, string expected)
    {
        MonoCanvas canvas = BarcodeScanTests.RenderLabel($"^FO200,200{command.Replace("{o}", orientation.ToString())}^FD{data}^FS");
        bool cropped = format == BarcodeFormat.DATA_MATRIX || format == BarcodeFormat.AZTEC;
        string? text = cropped ? ScanCropped(canvas, format) : BarcodeScanTests.Scan(canvas, format)?.Text;
        Assert.True(text != null, name + " " + orientation);
        Assert.Equal(expected, text);
    }

    private static string? ScanCropped(MonoCanvas canvas, BarcodeFormat format)
    {
        const int quietZone = 40;
        (int left, int top, int right, int bottom) = InkBounds(canvas);
        int x0 = System.Math.Max(0, left - quietZone);
        int y0 = System.Math.Max(0, top - quietZone);
        int width = System.Math.Min(canvas.Width, right + quietZone + 1) - x0;
        int height = System.Math.Min(canvas.Height, bottom + quietZone + 1) - y0;
        var gray = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                gray[(y * width) + x] = canvas.GetPixel(x0 + x, y0 + y) ? (byte)0 : (byte)255;
            }
        }

        var source = new RGBLuminanceSource(gray, width, height, RGBLuminanceSource.BitmapFormat.Gray8);
        var reader = new BarcodeReaderGeneric { AutoRotate = true };
        reader.Options.TryHarder = true;
        reader.Options.PossibleFormats = new List<BarcodeFormat> { format };
        return reader.Decode(source)?.Text;
    }

    private static (int Left, int Top, int Right, int Bottom) InkBounds(MonoCanvas canvas)
    {
        int left = canvas.Width;
        int top = canvas.Height;
        int right = -1;
        int bottom = -1;
        for (int y = 0; y < canvas.Height; y++)
        {
            for (int x = 0; x < canvas.Width; x++)
            {
                if (canvas.GetPixel(x, y))
                {
                    left = System.Math.Min(left, x);
                    right = System.Math.Max(right, x);
                    top = System.Math.Min(top, y);
                    bottom = System.Math.Max(bottom, y);
                }
            }
        }

        return (left, top, right, bottom);
    }

    [Theory]
    [MemberData(nameof(MaxiCodeOrientations))]
    public void MaxiCodeScansInEveryOrientation(char orientation, int mode, string data)
    {
        MonoCanvas canvas = BarcodeScanTests.RenderLabel($"^FW{orientation}^FO200,200^BD{mode}^FD{data}^FS");
        Assert.Equal(data, DecodeMaxiCode(canvas, orientation));
    }

    public static IEnumerable<object[]> MaxiCodeOrientations()
    {
        foreach (char orientation in "NRIB")
        {
            yield return new object[] { orientation, 4, "MAXICODE LABEL 0042" };
            yield return new object[] { orientation, 5, "Enhanced Error Correction" };
        }
    }

    private static string? DecodeMaxiCode(MonoCanvas canvas, char orientation)
    {
        (int left, int top, int right, int bottom) = InkBounds(canvas);
        int rotatedWidth = right - left + 1;
        int rotatedHeight = bottom - top + 1;
        bool swap = orientation == 'R' || orientation == 'B';
        int width = swap ? rotatedHeight : rotatedWidth;
        int height = swap ? rotatedWidth : rotatedHeight;
        const int margin = 8;
        int stride = width + (margin * 2);
        var pixels = new byte[stride * (height + (margin * 2))];
        System.Array.Fill(pixels, (byte)255);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sourceX;
                int sourceY;
                switch (orientation)
                {
                    case 'R':
                        sourceX = rotatedWidth - 1 - y;
                        sourceY = x;
                        break;
                    case 'I':
                        sourceX = rotatedWidth - 1 - x;
                        sourceY = rotatedHeight - 1 - y;
                        break;
                    case 'B':
                        sourceX = y;
                        sourceY = rotatedHeight - 1 - x;
                        break;
                    default:
                        sourceX = x;
                        sourceY = y;
                        break;
                }

                if (canvas.GetPixel(left + sourceX, top + sourceY))
                {
                    pixels[((y + margin) * stride) + x + margin] = 0;
                }
            }
        }

        var source = new RGBLuminanceSource(pixels, stride, height + (margin * 2), RGBLuminanceSource.BitmapFormat.Gray8);
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = false,
            Options = new DecodingOptions { TryHarder = true, PureBarcode = true, PossibleFormats = new[] { BarcodeFormat.MAXICODE } },
        };
        return reader.Decode(source)?.Text;
    }

    [Fact]
    public void MaxiCodeHasTheNominalPhysicalSizeOfAboutOneInch()
    {
        MonoCanvas canvas = BarcodeScanTests.RenderLabel("^FO100,100^BD4^FDSIZE CHECK^FS");
        (int left, _, int right, _) = InkBounds(canvas);
        double inches = (right - left + 1) / 203.2;
        Assert.InRange(inches, 0.95, 1.15);
    }
}
