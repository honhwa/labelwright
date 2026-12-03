using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Labelwright.Drawing;
using Labelwright.Engines;

namespace Labelwright.Tests;

internal static class StabilityCorpus
{
    private static readonly string[] Seeds =
    {
        "^XA^PW812^LL600^FO20,20^GB772,560,4^FS^FO40,40^GB300,120,6,B,3^FS^FO360,40^GB200,120,120^FS^FO360,40^FR^GB200,60,60^FS^FO40,200^A0N,60,60^FDEtiket sample label^FS^FO40,280^FB400,3,4,L^A0N,36,36^FDThis paragraph is wrapped by the field block command.^FS^FO40,420^BY3^BCN,90,Y,N^FD1234567890^FS^FO560,400^BQN,2,5^FDQA,hello etiket^FS^FO620,40^GFA,16,16,2,FF00FF00,,::0F0F0F0F0F0F0F0F^FS^XZ",
        "^XA^PW799^LL799^CI28^FT406,762^BY3,3,202^BCB,,Y,N^FD>;100200300400^FS^FO489,89^GB105,691,4^FS^FT515,748^A0B,19,28^FH\\^FD\u0130BRAH\u0130M \u015E\u00DCKR\u00DC A\u011EAO\u011ELU^FS^FT138,779^A0B,48,43^FH\\^FDARAS STANDART KARGO^FS^FT786,290^A0B,99,153^FH\\^FD\u0130ST^FS^FT194,38^A0N,21,16^FH\\^FDTakip No:123456789 MSI:77^FS^XZ",
        "^XA^PW799^LL799^POI^FT650,325^A0R,24,24^FH\\^FD\u00C7uval Kodu^FS^BY3,3,210^FT420,66^BCR,,N,N^FDTRP2026120300123^FS^FT755,20^A0R,28,28^FH\\^FDTRP2026120^FS^FO355,20^GB2,16,2^FS^XZ",
        "^XA^PW799^LL799^FO20,20^BY2^BCN,80,Y,N^FD123456789^FS^FO20,160^BY3,3,60^B3N,N,60,Y,N^FDABC-123^FS^FO20,300^BY2,3^B2N,60,Y,N^FD1234567890^FS^FO20,420^BY3^BQN,2,4^FDQA,https://example.com/x?id=42^FS^FO300,420^BY2^BCR,70,Y,N^FD>;1002003004^FS^XZ",
        "^XA^PW799^LL799^CI28^FO20,20^A0N,40,40^FDHello World 123^FS^FO20,100^A0N,60,60^FD\u0130\u011E\u015E \u0131\u00E7\u00F6\u00FC \u00C7\u00D6\u00DC^FS^FO20,200^FB300,4,0,J^A0N,30,30^FDThis is a long wrapped paragraph of text for the block^FS^FT20,500^A0N,50,50^FDBaseline^FS^FO20,520^AAN,18,10^FDBitmap font A^FS^FO20,560^ADN,36,20^FDBitmap font D^FS^FO600,20^A0B,40,40^FDRotated^FS^FO600,300^A0I,40,40^FDInverted^FS^FO600,400^A0R,40,40^FDRight^FS^XZ",
        "^XA^PW400^LL300^LRY^POI^LH10,10^LS5^CI28^FO5,5^FR^GB50,50,5,W,8^FS^FO0,0^GFA,8,8,1,FF00FF00FF00FF00^FS^XZ^XA^FO1,1^GB2,2,2^FS^XZ",
        "^XA^PW799^LL799^FO50,50^BQN,2,6^FDMA,\u00C7a\u011Fr\u0131 \u00F6\u011Fle \u015Fu\u00F6 \u0130stanbul^FS^FO400,50^BQR,2,3^FDQA,0123456789012345678901234567890^FS^FO100,400^B3N,Y,50,Y,Y^FDCODE39 TEST^FS^FO100,500^B2N,50,Y,N,Y^FD12345^FS^XZ",
    };

    private const string Alphabet = "^~,.:;!_\\&-+0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz \u00DC";

    private static readonly string[] Snippets =
    {
        "^XA", "^XZ", "^FS", "^FD", "^FO", "^FT", "^GB", "^GFA,", "^FB", "^BC", "^BQ", "^B3", "^B2", "^BY", "^A0", "^AAN", "^CF", "^PW", "^LL", "^LH", "^FW", "^FH", "^FR", "^CI28", "99999", "0", ",,,,", "\\&", "Y", "N", "I", "R", "B",
    };

    public static IReadOnlyList<string> Labels()
    {
        var result = new List<string>(Seeds);
        var random = new Random(20261203);
        for (int i = 0; i < 240; i++)
        {
            var builder = new StringBuilder(Seeds[random.Next(Seeds.Length)]);
            int mutations = 1 + random.Next(6);
            for (int m = 0; m < mutations; m++)
            {
                int position = random.Next(builder.Length + 1);
                switch (random.Next(4))
                {
                    case 0:
                        builder.Insert(position, Alphabet[random.Next(Alphabet.Length)]);
                        break;
                    case 1:
                        if (position < builder.Length)
                        {
                            builder.Remove(position, Math.Min(builder.Length - position, 1 + random.Next(5)));
                        }

                        break;
                    case 2:
                        if (position < builder.Length)
                        {
                            builder[position] = Alphabet[random.Next(Alphabet.Length)];
                        }

                        break;
                    default:
                        builder.Insert(position, Snippets[random.Next(Snippets.Length)]);
                        break;
                }
            }

            result.Add(builder.ToString());
        }

        return result;
    }

    public static string Hash(string zpl)
    {
        var options = new RenderOptions { MaxWorkUnits = 60_000_000, MaxLabels = 20, MaxFieldsPerLabel = 500 };
        try
        {
            var canvases = ZplRenderer.RenderCanvases(zpl, options, new FontTextEngine(), new SymbolBarcodeEngine());
            var builder = new StringBuilder();
            foreach (var canvas in canvases)
            {
                builder.Append(canvas.Width).Append('x').Append(canvas.Height).Append(':');
                builder.Append(Convert.ToHexString(SHA256.HashData(canvas.Bits)), 0, 16).Append(';');
            }

            return builder.ToString();
        }
        catch (ZplLimitException)
        {
            return "limit";
        }
    }
}
