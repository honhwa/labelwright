using System.Collections.Generic;
using System.Text;

namespace Labelwright.Zpl;

internal enum CommandSupport
{
    Implemented,
    IgnoredPrinterControl,
    Unsupported,
}

internal sealed class CommandEntry
{
    public CommandEntry(bool tilde, string code, CommandId id, CommandSupport support, string description)
    {
        Tilde = tilde;
        Code = code;
        Id = id;
        Support = support;
        Description = description;
    }

    public bool Tilde { get; }

    public string Code { get; }

    public CommandId Id { get; }

    public CommandSupport Support { get; }

    public string Description { get; }

    public string Name => (Tilde ? "~" : "^") + Code;
}

internal static class CommandCatalog
{
    private static readonly List<CommandEntry> Entries = Build();
    private static readonly Dictionary<int, CommandEntry> Index = BuildIndex();

    public static IReadOnlyList<CommandEntry> All => Entries;

    public static CommandEntry? Lookup(bool tilde, char first, char second)
    {
        return Index.TryGetValue(Key(tilde, first, second), out CommandEntry? entry) ? entry : null;
    }

    public static string ToMarkdownTable()
    {
        var builder = new StringBuilder();
        builder.Append("| Command | Status | Description |\n");
        builder.Append("|---|---|---|\n");
        foreach (CommandEntry entry in Entries)
        {
            string status = entry.Support switch
            {
                CommandSupport.Implemented => "implemented",
                CommandSupport.IgnoredPrinterControl => "ignored printer control",
                _ => "warned, not rendered",
            };
            builder.Append("| `").Append(entry.Name).Append("` | ").Append(status).Append(" | ").Append(entry.Description).Append(" |\n");
        }

        return builder.ToString();
    }

    private static int Key(bool tilde, char first, char second)
    {
        return ((tilde ? 1 : 0) << 16) | (char.ToUpperInvariant(first) << 8) | char.ToUpperInvariant(second);
    }

    private static Dictionary<int, CommandEntry> BuildIndex()
    {
        var index = new Dictionary<int, CommandEntry>();
        foreach (CommandEntry entry in Entries)
        {
            index[Key(entry.Tilde, entry.Code[0], entry.Code.Length > 1 ? entry.Code[1] : '\0')] = entry;
        }

        return index;
    }

    private static List<CommandEntry> Build()
    {
        var list = new List<CommandEntry>();
        var seen = new HashSet<string>();
        void Add(string code, CommandId id, string description, bool tilde = false)
        {
            if (seen.Add((tilde ? "~" : "^") + code))
            {
                list.Add(new CommandEntry(tilde, code, id, CommandSupport.Implemented, description));
            }
        }

        void Ignore(string codes, bool tilde = false)
        {
            foreach (string code in codes.Split(' '))
            {
                if (seen.Add((tilde ? "~" : "^") + code))
                {
                    list.Add(new CommandEntry(tilde, code, CommandId.PrinterControl, CommandSupport.IgnoredPrinterControl, "printer or device control, no effect on the image"));
                }
            }
        }

        void Unsupported(string code, string description, bool tilde = false)
        {
            if (seen.Add((tilde ? "~" : "^") + code))
            {
                list.Add(new CommandEntry(tilde, code, CommandId.Unknown, CommandSupport.Unsupported, description));
            }
        }

        Add("XA", CommandId.StartLabel, "start format");
        Add("XZ", CommandId.EndLabel, "end format");
        Add("FO", CommandId.FieldOrigin, "field origin with justification");
        Add("FT", CommandId.FieldTypeset, "field typeset (baseline) with justification");
        Add("FD", CommandId.FieldData, "field data");
        Add("FV", CommandId.FieldData, "field variable data");
        Add("FS", CommandId.FieldSeparator, "field separator");
        Add("FH", CommandId.FieldHex, "field hexadecimal indicator");
        Add("FW", CommandId.FieldOrientation, "field orientation and default justification");
        Add("FR", CommandId.FieldReverse, "field reverse print");
        Add("FB", CommandId.FieldBlock, "field block with wrapping, hanging indent and soft hyphens");
        Add("FX", CommandId.FieldComment, "comment");
        Add("FN", CommandId.FieldNumber, "field number for stored formats");
        Add("FP", CommandId.FieldParameter, "field parameter: direction and gap");
        Add("FC", CommandId.FieldClock, "clock indicators");
        Add("SO", CommandId.ClockOffset, "secondary and tertiary clock offsets");
        Add("SN", CommandId.SerialNumber, "serialization data (first value rendered)");
        Add("SF", CommandId.SerialFormat, "serialization format (first value rendered)");
        Add("TB", CommandId.TextBlock, "text block");
        Add("CF", CommandId.ChangeFont, "change default font");
        Add("A", CommandId.Font, "scalable and bitmap fonts, including ^A@ and aliases");
        Add("CW", CommandId.FontAlias, "font identifier alias");
        Add("CI", CommandId.CharacterSet, "international character set and code page");
        Add("CC", CommandId.ChangeCaret, "change format prefix");
        Add("CT", CommandId.ChangeTilde, "change control prefix");
        Add("CD", CommandId.ChangeDelimiter, "change delimiter");
        Add("CC", CommandId.ChangeCaret, "change format prefix", true);
        Add("CT", CommandId.ChangeTilde, "change control prefix", true);
        Add("CD", CommandId.ChangeDelimiter, "change delimiter", true);
        Add("GB", CommandId.GraphicBox, "graphic box");
        Add("GC", CommandId.GraphicCircle, "graphic circle");
        Add("GD", CommandId.GraphicDiagonal, "graphic diagonal line");
        Add("GE", CommandId.GraphicEllipse, "graphic ellipse");
        Add("GS", CommandId.GraphicSymbol, "graphic symbol (registered, copyright, trademark)");
        Add("GF", CommandId.GraphicField, "graphic field: A, B, C, :Z64: and :B64: with CRC");
        Add("DG", CommandId.DownloadGraphic, "download graphic", true);
        Add("XG", CommandId.RecallGraphic, "recall graphic with magnification");
        Add("IM", CommandId.ImageMove, "image move");
        Add("IL", CommandId.ImageLoad, "image load");
        Add("ID", CommandId.ImageDelete, "image delete");
        Add("IS", CommandId.ImageSave, "image save");
        Add("EG", CommandId.EraseGraphics, "erase downloaded graphics");
        Add("EG", CommandId.EraseGraphics, "erase downloaded graphics", true);
        Add("DF", CommandId.DownloadFormat, "download (store) format");
        Add("XF", CommandId.RecallFormat, "recall stored format");
        Add("BY", CommandId.BarcodeDefaults, "barcode field defaults");
        Add("BC", CommandId.Code128, "Code 128");
        Add("B3", CommandId.Code39, "Code 39");
        Add("B2", CommandId.Interleaved2of5, "Interleaved 2 of 5");
        Add("BQ", CommandId.QrCode, "QR Code");
        foreach (BarcodeCommandSpec spec in BarcodeCommands.All)
        {
            if (spec.Code != "BC" && spec.Code != "B3" && spec.Code != "B2" && spec.Code != "BQ")
            {
                Add(spec.Code, CommandId.OtherBarcode, spec.Description);
            }
        }

        Add("PW", CommandId.PrintWidth, "print width");
        Add("LL", CommandId.LabelLength, "label length");
        Add("LH", CommandId.LabelHome, "label home");
        Add("LS", CommandId.LabelShift, "label shift");
        Add("LT", CommandId.LabelTop, "label top");
        Add("LR", CommandId.LabelReverse, "label reverse print");
        Add("PO", CommandId.PrintOrientation, "print orientation");
        Add("PM", CommandId.PrintMirror, "print mirror");
        Add("MU", CommandId.MeasurementUnits, "set units of measurement");
        Add("JM", CommandId.ResolutionMode, "set dots per millimetre mode");
        Add("DY", CommandId.DownloadObject, "download objects (accepted, nothing stored)");
        Add("DY", CommandId.DownloadObject, "download objects (accepted, nothing stored)", true);

        Unsupported("PA", "advanced text properties are not applied");
        Unsupported("FM", "multiple field origin locations are not applied");
        Unsupported("TO", "object transfer is not applied");
        Unsupported("DB", "bitmap font download is not supported", true);
        Unsupported("DE", "encoding table download is not supported", true);
        Unsupported("DS", "scalable font download is not supported", true);
        Unsupported("DT", "TrueType font download is not supported", true);
        Unsupported("DU", "unbounded TrueType font download is not supported", true);

        Ignore("CM CO CV HG HH HV HW HY HZ JB JC JD JE JF JG JH JI JJ JL JN JO JP JQ JR JS JT JU JW JX JZ KC KD KL KN KP LF MA MC MD MF MI ML MM MN MP MT NC ND NI NN NP NS NT PF PH PN PP PQ PR SC SD SE SL SP SQ SR SS SX SZ WA WD WE WI WL WP WR WS XB");
        Ignore("HB HD HI HM HQ HS HU JA JB JC JD JE JF JG JI JL JN JO JP JQ JR JS JX KB NC ND NR NT PH PP PR PS RO SD TA WC WQ", true);
        return list;
    }
}
