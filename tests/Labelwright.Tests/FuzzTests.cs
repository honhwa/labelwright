using System;
using System.Diagnostics;
using Labelwright.Engines;
using System.Text;
using Xunit;

namespace Labelwright.Tests;

public class FuzzTests
{
    private static readonly string[] Corpus =
    {
        "^XA^PW812^LL600^FO20,20^GB772,560,4^FS^FO40,200^A0N,60,60^FDLabel text^FS^XZ",
        "^XA^FO10,10^FB300,4,5,J,10^A0N,30,30^FDWrapped text with several words \\& and a break^FS^XZ",
        "^XA^FO40,420^BY3,2.5,80^BCN,90,Y,N,N,A^FD1234567890^FS^FO10,10^B3N,Y,50^FDABC^FS^FO10,100^B2N,60,N,N,Y^FD1234^FS^XZ",
        "^XA^FO560,400^BQN,2,5^FDQA,hello^FS^FWR^FT100,100^A0,40^FH^FD_41_C3_9C^FS^XZ",
        "^XA^FO0,0^GFA,16,16,2,FF00FF00,,::0F0F0F0F0F0F0F0F^FS^FO0,0^GFA,4,4,2,gF!^FS^XZ",
        "^XA^LRY^POI^LH10,10^LS5^CI28^FO5,5^FR^GB50,50,5,W,8^FS^XZ^XA^FO1,1^GB2,2,2^FS^XZ",
        "~TA000~JSN^XA^PQ3,0,1,Y^MMT^FX comment^CFB,20,10^FO1,1^FDtext^FS^XZ",
        "~DGR:LOGO.GRF,4,2,FF00FF00^XA^DFR:T.ZPL^FS^FO0,0^FN1^A0N,30,30^FS^FO0,50^XGR:LOGO.GRF,3,3^FS^XZ^XA^PW300^LL200^XFR:T.ZPL^FN1^FDvalue^FS^XZ",
        "^XA^PW300^LL300^FO10,10^GC50,5,B^FS^FO80,10^GE60,30,4^FS^FO10,100^GD80,40,5,B,L^FS^FO200,10^GSN,30,30^FDA^FS^XZ",
        "^XA^PW400^LL300^MUM^LT5^PMY^FO5,5,1^FPV,3^A0N,30,30^FC%^FD%Y-%m-%d^FS^FO5,50^TBN,200,60^FDblock of text for the text block^FS^XZ",
        "^XA^PW400^LL300^CWQ,E:ARIAL.TTF^FO0,0^AQN,30,20^FDa^FS^FO0,40^A@N,30,20,E:ARIAL.TTF^FDb^FS^CI13,65,66^FH^FD_41^FS^XZ",
        "^XA^PW400^LL300^FO0,0^B7N,10,3,5^FDabc^FS^FO0,50^BXN,6^FDdata^FS^FO0,100^BEN,50^FD123456789012^FS^FO0,200^BDN^FDmaxi^FS^XZ",
        "^XA^CC#^PW100#LL100#FO0,0#GB10,10,10#FS#XZ~CT@^XA^CD;^FO1;1^GB3;3;3^FS^XZ",
    };

    private const string Alphabet = "^~,.:;!_\\&-+0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz \r\n\t\u00DC\u0000\uD800";

    private static readonly string[] Snippets =
    {
        "^FN", "^DF", "^XF", "~DG", "^XG", "^IM", "^IL", "^ID", "^IS", "~EG", "^GC", "^GD", "^GE", "^GS", "^FP", "^TB", "^LT", "^PM", "^MU", "^JM", "^SN", "^SF", "^FC", "^SO", "^CW", "^A@", "^CC", "^CT", "^CD", "~CC", "~DY", "^BX", "^B7", "^BD", "^B0", "^BE", "R:A.GRF", "E:F.ZPL", "%Y", "MUM", "MUI",
        "^XA", "^XZ", "^FS", "^FD", "^FO", "^FT", "^GB", "^GF", "^GFA,", "^FB", "^BC", "^BQ", "^B3", "^B2", "^BY", "^A0", "^AAN", "^CF",
        "^PW", "^LL", "^LH", "^LS", "^LR", "^PO", "^FW", "^FH", "^FR", "^CI28", "99999999999", "-99999999999", "2147483647", "-2147483648",
        "4294967296", "0", ",,,,", "\\&", "_FF", ":Z64:", ":B64:", "zzzz", "!!!!", "::::", "NaN", "1e308", "Y", "N", "I", "R", "B", "W",
    };

    private static RenderOptions FuzzOptions()
    {
        return new RenderOptions
        {
            MaxWorkUnits = 30_000_000,
            MaxLabels = 20,
            MaxInputLength = 200_000,
            MaxFieldsPerLabel = 500,
            MaxFieldDataLength = 4_000,
            MaxGraphicBytes = 100_000,
        };
    }

    private static void RunOne(string zpl, RenderOptions options)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            ZplRenderer.RenderPng(zpl, options);
        }
        catch (ZplLimitException)
        {
        }

        watch.Stop();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed} for input of length {zpl.Length}: {Truncate(zpl)}");
    }

    private static string Truncate(string text)
    {
        return text.Length <= 300 ? text : text.Substring(0, 300);
    }

    private static string Mutate(Random random, string source)
    {
        var builder = new StringBuilder(source);
        int mutations = 1 + random.Next(8);
        for (int i = 0; i < mutations; i++)
        {
            int position = builder.Length == 0 ? 0 : random.Next(builder.Length + 1);
            switch (random.Next(6))
            {
                case 0:
                    builder.Insert(position, Alphabet[random.Next(Alphabet.Length)]);
                    break;
                case 1:
                    if (position < builder.Length)
                    {
                        builder.Remove(position, Math.Min(builder.Length - position, 1 + random.Next(6)));
                    }

                    break;
                case 2:
                    if (position < builder.Length)
                    {
                        builder[position] = Alphabet[random.Next(Alphabet.Length)];
                    }

                    break;
                case 3:
                    builder.Insert(position, Snippets[random.Next(Snippets.Length)]);
                    break;
                case 4:
                    if (builder.Length > 0)
                    {
                        int from = random.Next(builder.Length);
                        int length = Math.Min(builder.Length - from, 1 + random.Next(40));
                        builder.Insert(position, builder.ToString(from, length));
                    }

                    break;
                default:
                    builder.Insert(position, ((char)random.Next(0, 0x2FFF)).ToString());
                    break;
            }
        }

        return builder.ToString();
    }

    private static string RandomSoup(Random random)
    {
        var builder = new StringBuilder("^XA");
        int tokens = random.Next(1, 60);
        for (int i = 0; i < tokens; i++)
        {
            builder.Append(Snippets[random.Next(Snippets.Length)]);
            int parameters = random.Next(0, 6);
            for (int p = 0; p < parameters; p++)
            {
                if (p > 0)
                {
                    builder.Append(',');
                }

                switch (random.Next(4))
                {
                    case 0:
                        builder.Append(random.Next(-50, 3000));
                        break;
                    case 1:
                        builder.Append(Snippets[random.Next(Snippets.Length)]);
                        break;
                    case 2:
                        builder.Append(Alphabet[random.Next(Alphabet.Length)]);
                        break;
                    default:
                        builder.Append(random.NextInt64());
                        break;
                }
            }
        }

        builder.Append("^XZ");
        return builder.ToString();
    }

    [Fact]
    public void MutatedSamplesNeverThrowOrHang()
    {
        var random = new Random(20260101);
        RenderOptions options = FuzzOptions();
        for (int i = 0; i < 2500; i++)
        {
            string source = Corpus[random.Next(Corpus.Length)];
            RunOne(Mutate(random, source), options);
        }
    }

    [Fact]
    public void RandomCommandSoupNeverThrowsOrHangs()
    {
        var random = new Random(777);
        RenderOptions options = FuzzOptions();
        for (int i = 0; i < 2500; i++)
        {
            RunOne(RandomSoup(random), options);
        }
    }

    [Fact]
    public void RandomCharactersNeverThrowOrHang()
    {
        var random = new Random(4242);
        RenderOptions options = FuzzOptions();
        for (int i = 0; i < 1500; i++)
        {
            var builder = new StringBuilder("^XA");
            int length = random.Next(0, 400);
            for (int c = 0; c < length; c++)
            {
                builder.Append(random.Next(3) == 0 ? (char)random.Next(0, 0xFFFF) : Alphabet[random.Next(Alphabet.Length)]);
            }

            RunOne(builder.ToString(), options);
        }
    }

    [Fact]
    public void RepeatedHeavyCommandsHitTheWorkLimitInsteadOfHanging()
    {
        RenderOptions options = FuzzOptions();
        string[] heavy =
        {
            "^FO0,0^GB4000,8000,2000,B,8^FS",
            "^FO0,0^FR^GB812,1218,812^FS",
            "^FO0,0^FB4000,1000,0,J^A0N,200,200^FDa b c d e f g h i j k l m n o p q r s t u v w x y z^FS",
            "^FO0,0^BQN,2,10^FDQA,x^FS",
            "^FO0,0^GFA,1048576,1048576,1,zzzzzzzzzzzzzzzzzzzzzzF^FS",
        };

        foreach (string command in heavy)
        {
            var builder = new StringBuilder("^XA");
            for (int i = 0; i < 400; i++)
            {
                builder.Append(command);
            }

            builder.Append("^XZ");
            RunOne(builder.ToString(), options);
        }
    }

    [Fact]
    public void HostileEnginesNeverBreakTheContract()
    {
        var random = new Random(99);
        var hostile = new HostileEngine();
        RenderOptions options = FuzzOptions();
        for (int i = 0; i < 500; i++)
        {
            try
            {
                ZplRenderer.RenderCanvases(RandomSoup(random), options, new FakeTextEngine(), hostile);
                ZplRenderer.RenderCanvases(RandomSoup(random), options, hostile, new FakeBarcodeEngine());
            }
            catch (ZplLimitException)
            {
            }
        }
    }

    private static readonly string[] NewCommands =
    {
        "^FN1", "^FN9999", "^DFR:A.ZPL", "^XFR:A.ZPL", "~DGR:A.GRF,4,2,FF00FF00", "~DGR:B.GRF,99999999,1,", "^XGR:A.GRF,3,3", "^IMR:A.GRF", "^ILR:A.GRF", "^IDR:*.GRF", "^ISR:S.GRF,N", "~EG",
        "^GC999999,99999,B", "^GD99999,99999,99,W,L", "^GE99999,99999,3", "^GSN,99999,99999", "^FPV,99999", "^FPR", "^TBR,99999,99999", "^LT-99999", "^PMY", "^MUM", "^MUI", "^MUD,1,99999",
        "^JMB", "^SN001,1,Y", "^SFAAA", "^FC%", "^FC", "^SO2,99999,-99999,1,1,1,1", "^CWQ,E:X.TTF", "^AQN,30,20", "^A@N,30,20,E:X.TTF", "^CC#", "^CT@", "^CD;", "~CC#", "~CT@", "^CI13,1,2,3,4", "~DYR:X.PNG,B,P,1,0,x",
        "^B7N,10,3,5,10,Y", "^BXN,6,200,20,20", "^BDN", "^BEN,50", "^B0N,5", "^BKN,Y,30,N,Y,A,B", "^BTN,2,3.0,40", "^FO5,5,1", "^FT5,5,2", "^FW,1", "^FB30,3,0,J,5", "^FD%Y %m %d", "^FDab\u005C(*)cd\u005C&ef\u005C\u005Cgh", "^GFA,8,8,1,:Z64:eJwBAAD//w==:0000",
        "^FS", "^FD", "^FO10,10", "^XA", "^XZ", "^XA^PW200^LL200", "^FX note", "~JS", "^MMT", "^PQ1", "^ZZ",
    };

    private static string NewCommandSoup(Random random)
    {
        var builder = new StringBuilder();
        int parts = random.Next(1, 80);
        for (int i = 0; i < parts; i++)
        {
            builder.Append(NewCommands[random.Next(NewCommands.Length)]);
            if (random.Next(5) == 0)
            {
                builder.Append(Alphabet[random.Next(Alphabet.Length)]);
            }
        }

        return builder.ToString();
    }

    [Fact]
    public void NewCommandSoupNeverThrowsOrHangs()
    {
        var random = new Random(31337);
        RenderOptions options = FuzzOptions();
        for (int i = 0; i < 3000; i++)
        {
            RunOne(NewCommandSoup(random), options);
        }
    }

    [Fact]
    public void NewCommandSoupThroughTheResultApiNeverThrowsOrHangs()
    {
        var random = new Random(2718);
        RenderOptions options = FuzzOptions();
        options.MaxWarnings = 20;
        for (int i = 0; i < 1500; i++)
        {
            try
            {
                RenderResult result = ZplRenderer.Render(NewCommandSoup(random), options);
                Assert.True(result.Warnings.Count <= 21);
            }
            catch (ZplLimitException)
            {
            }
        }
    }

    [Fact]
    public void NewCommandSoupWithHooksAndHostileEnginesNeverBreaksTheContract()
    {
        var random = new Random(161803);
        RenderOptions options = FuzzOptions();
        var hooks = new HookTextEngine { ExtendedFonts = true, CodePageDecoder = page => page % 2 == 0 ? null : "x" };
        hooks.Fonts["E:X.TTF"] = 'W';
        var hostile = new HostileEngine();
        for (int i = 0; i < 700; i++)
        {
            string zpl = NewCommandSoup(random);
            try
            {
                ZplRenderer.Render(zpl, options, hooks, new RecordingBarcodeEngine { Responder = request => Labelwright.Barcodes.BarcodeResult.From(new Labelwright.Barcodes.LinearSymbol { Runs = new[] { 1, 2, 3 }, TotalWidth = 6, Text = request.Data }) });
                ZplRenderer.Render(zpl, options, new FakeTextEngine(), hostile);
                ZplRenderer.Render(zpl, options, hostile, new FakeBarcodeEngine());
            }
            catch (ZplLimitException)
            {
            }
        }
    }

    [Fact]
    public void StoredFormatAmplificationIsBoundedByTheWorkBudget()
    {
        var builder = new StringBuilder("^XA^DFR:A.ZPL^FS");
        for (int i = 0; i < 2000; i++)
        {
            builder.Append("^FO0,0^GB800,1000,800^FS");
        }

        builder.Append("^XZ");
        for (int i = 0; i < 50; i++)
        {
            builder.Append("^XA^PW800^LL1000^XFR:A.ZPL^XZ");
        }

        var options = new RenderOptions { MaxWorkUnits = 50_000_000, MaxFieldsPerLabel = 10_000, MaxStoredFormatBytes = 1_000_000 };
        var watch = Stopwatch.StartNew();
        Assert.Throws<ZplLimitException>(() => ZplRenderer.Render(builder.ToString(), options));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
    }

    [Fact]
    public void SelfReferencingStoredFormatsDoNotRecurse()
    {
        var options = FuzzOptions();
        string zpl = "^XA^DFR:A.ZPL^FS^XFR:A.ZPL^DFR:B.ZPL^FS^XFR:B.ZPL^FO0,0^GB4,4,4^FS^XZ^XA^XFR:A.ZPL^XZ^XA^XFR:B.ZPL^XZ";
        RenderResult result = ZplRenderer.Render(zpl, options);
        Assert.Equal(2, result.Labels.Count);
    }

    [Fact]
    public void StoreChurnStaysWithinTheConfiguredBounds()
    {
        var options = new RenderOptions { MaxStoredGraphics = 4, MaxStoredGraphicBytes = 2000, MaxStoredFormats = 4, MaxStoredFormatBytes = 2000, MaxWarnings = 10, MaxLabels = 1000 };
        var builder = new StringBuilder();
        for (int i = 0; i < 400; i++)
        {
            builder.Append("~DGR:G").Append(i).Append(".GRF,100,10,").Append(new string('F', 200));
            builder.Append("^XA^DFR:F").Append(i).Append(".ZPL^FS").Append(new string('x', 300)).Append("^XZ");
        }

        RenderResult result = ZplRenderer.Render(builder.ToString(), options);
        Assert.True(result.Warnings.Count <= 11);
    }
}
