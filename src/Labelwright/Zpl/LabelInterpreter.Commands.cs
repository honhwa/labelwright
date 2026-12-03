using System;
using System.Collections.Generic;
using Labelwright.Drawing;
using Labelwright.Engines;
using Labelwright.Text.Encodings;

namespace Labelwright.Zpl;

internal sealed partial class LabelInterpreter
{
    private int Dots(int index, int fallback, int min, int max)
    {
        if (settings.UnitScale == 1.0)
        {
            return parameters.Int(index, fallback, min, max);
        }

        if (!parameters.Has(index))
        {
            return fallback;
        }

        double value = parameters.Double(index, 0, -1_000_000, 1_000_000);
        long scaled = (long)Math.Round(value * settings.UnitScale);
        return (int)Math.Clamp(scaled, min, max);
    }

    private void ApplyUnits(ZplCommand command)
    {
        if (command.Id == CommandId.ResolutionMode)
        {
            resolutionScale = parameters.Letter(0, 'A') == 'B' ? 2.0 : 1.0;
        }
        else
        {
            char unit = parameters.Letter(0, 'D');
            int baseDpi = parameters.Int(1, 0, 0, 2400);
            int targetDpi = parameters.Int(2, 0, 0, 2400);
            if (unit == 'I')
            {
                unitScale = 25.4 * options.Dpmm;
            }
            else if (unit == 'M')
            {
                unitScale = options.Dpmm;
            }
            else
            {
                unitScale = baseDpi > 0 && targetDpi > 0 ? (double)targetDpi / baseDpi : 1.0;
            }
        }

        settings.UnitScale = unitScale * resolutionScale;
    }

    private void ExecuteOutsideLabel(ZplCommand command)
    {
        switch (command.Id)
        {
            case CommandId.ChangeCaret:
            case CommandId.ChangeTilde:
            case CommandId.ChangeDelimiter:
            case CommandId.DownloadGraphic:
            case CommandId.EraseGraphics:
            case CommandId.DownloadObject:
            case CommandId.PrinterControl:
                Execute(command);
                ReportClamps(command);
                return;
        }

        if (command.First == '\0')
        {
            return;
        }

        if (command.Id == CommandId.Unknown)
        {
            CommandEntry? entry = CommandCatalog.Lookup(command.Tilde, command.First, command.Second);
            Warn(WarningKind.Unsupported, command, entry != null ? entry.Description : "unknown command");
            return;
        }

        Warn(WarningKind.Unsupported, command, "the command is outside a ^XA ... ^XZ format and was ignored");
    }

    private void Execute(ZplCommand command)
    {
        switch (command.Id)
        {
            case CommandId.FieldOrigin:
                FlushPendingField();
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                cursorX = Dots(0, 0, -CoordinateLimit, CoordinateLimit);
                cursorY = Dots(1, 0, -CoordinateLimit, CoordinateLimit);
                field.Justification = parameters.Has(2) ? parameters.Int(2, 0, 0, 2) : -1;
                field.UseTypeset = false;
                break;
            case CommandId.FieldTypeset:
                FlushPendingField();
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                cursorX = Dots(0, cursorX, -CoordinateLimit, CoordinateLimit);
                cursorY = Dots(1, cursorY, -CoordinateLimit, CoordinateLimit);
                field.Justification = parameters.Has(2) ? parameters.Int(2, 0, 0, 2) : -1;
                field.UseTypeset = true;
                break;
            case CommandId.FieldData:
                SetFieldData(command);
                break;
            case CommandId.FieldSeparator:
                FlushField();
                break;
            case CommandId.FieldHex:
                field.HexEnabled = true;
                ReadOnlySpan<char> indicator = input.AsSpan(command.ParameterStart, command.ParameterLength).TrimStart();
                field.HexIndicator = indicator.Length > 0 ? indicator[0] : '_';
                break;
            case CommandId.FieldOrientation:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
                settings.FieldOrientation = ReadOrientation(0, settings.FieldOrientation);
                settings.DefaultJustification = parameters.Has(1) ? parameters.Int(1, 0, 0, 2) : settings.DefaultJustification;
                break;
            case CommandId.FieldReverse:
                field.Reverse = true;
                break;
            case CommandId.FieldBlock:
                ReadBlock(command);
                break;
            case CommandId.TextBlock:
                ReadTextBlock(command);
                break;
            case CommandId.FieldNumber:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                field.FieldNumber = parameters.Int(0, 0, 0, 9999);
                break;
            case CommandId.FieldParameter:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
                char direction = parameters.Letter(0, 'H');
                field.Direction = direction == 'V' || direction == 'R' ? direction : 'H';
                field.DirectionGap = Dots(1, 0, 0, 9999);
                break;
            case CommandId.FieldClock:
                ReadClockIndicators(command);
                break;
            case CommandId.ClockOffset:
                ReadClockOffset(command);
                break;
            case CommandId.SerialNumber:
                ReadSerialNumber(command);
                break;
            case CommandId.SerialFormat:
                break;
            case CommandId.ChangeFont:
                ReadDefaultFont(command);
                break;
            case CommandId.Font:
                ReadFieldFont(command);
                break;
            case CommandId.FontAlias:
                ReadFontAlias(command);
                break;
            case CommandId.CharacterSet:
                ReadCharacterSet(command);
                break;
            case CommandId.GraphicBox:
                ReadBox(command);
                break;
            case CommandId.GraphicCircle:
            case CommandId.GraphicEllipse:
            case CommandId.GraphicDiagonal:
                ReadShape(command);
                break;
            case CommandId.GraphicSymbol:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                field.Symbol = new SymbolSpec
                {
                    Position = positionBase + command.Position,
                    Orientation = ReadOrientation(0, '\0'),
                    Height = Dots(1, settings.DefaultFontHeight, 1, DimensionLimit),
                    Width = Dots(2, 0, 0, DimensionLimit),
                };
                break;
            case CommandId.GraphicField:
                ReadGraphic(command);
                break;
            case CommandId.DownloadGraphic:
                ReadDownloadGraphic(command);
                break;
            case CommandId.RecallGraphic:
            case CommandId.ImageMove:
                ReadRecall(command);
                break;
            case CommandId.ImageLoad:
                LoadImage(command);
                break;
            case CommandId.ImageDelete:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                stored.DeleteGraphics(StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.GraphicExtension));
                break;
            case CommandId.ImageSave:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
                imageSaveName = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.GraphicExtension);
                imageSavePrint = parameters.Letter(1, 'Y') != 'N';
                break;
            case CommandId.EraseGraphics:
                stored.ClearGraphics();
                break;
            case CommandId.DownloadFormat:
                if (runningStoredFormat)
                {
                    Warn(WarningKind.Unsupported, command, "a format cannot be stored from inside a stored format");
                    break;
                }

                FlushPendingField();
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                storingFormat = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.FormatExtension);
                storingStart = command.ParameterStart + command.ParameterLength;
                break;
            case CommandId.RecallFormat:
                if (runningStoredFormat)
                {
                    Warn(WarningKind.Unsupported, command, "a format cannot be recalled from inside a stored format");
                    break;
                }

                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                recallFormat = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.FormatExtension);
                recallPosition = command.Position;
                break;
            case CommandId.BarcodeDefaults:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                settings.ModuleWidth = parameters.Int(0, settings.ModuleWidth, 1, 10);
                settings.Ratio = parameters.Double(1, settings.Ratio, 2.0, 3.0);
                settings.BarHeight = Dots(2, settings.BarHeight, 1, options.MaxHeightDots);
                break;
            case CommandId.Code128:
            case CommandId.Code39:
            case CommandId.Interleaved2of5:
            case CommandId.QrCode:
            case CommandId.OtherBarcode:
                ReadBarcode(command);
                break;
            case CommandId.PrintWidth:
            case CommandId.LabelLength:
                break;
            case CommandId.LabelHome:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
                homeX = Dots(0, 0, -CoordinateLimit, CoordinateLimit);
                homeY = Dots(1, 0, -CoordinateLimit, CoordinateLimit);
                break;
            case CommandId.LabelShift:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                labelShift = Dots(0, 0, -CoordinateLimit, CoordinateLimit);
                break;
            case CommandId.LabelTop:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                labelTop = Dots(0, 0, -CoordinateLimit, CoordinateLimit);
                break;
            case CommandId.LabelReverse:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                reverseAll = parameters.Letter(0, 'N') == 'Y';
                break;
            case CommandId.PrintOrientation:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
                inverted = parameters.Letter(0, 'N') == 'I';
                break;
            case CommandId.PrintMirror:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
                mirrored = parameters.Letter(0, 'N') == 'Y';
                break;
            case CommandId.MeasurementUnits:
            case CommandId.ResolutionMode:
                parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
                ApplyUnits(command);
                break;
            case CommandId.ChangeCaret:
                ChangePrefix(command, true);
                break;
            case CommandId.ChangeTilde:
                ChangePrefix(command, false);
                break;
            case CommandId.ChangeDelimiter:
                ChangeDelimiter(command);
                break;
            case CommandId.DownloadObject:
                Warn(WarningKind.Unsupported, command, "downloaded objects are accepted but not stored because Labelwright has no image or font decoders");
                break;
            case CommandId.FieldComment:
                break;
            case CommandId.PrinterControl:
                Warn(WarningKind.IgnoredPrinterControl, command, "printer control command ignored");
                break;
            default:
                ReportUnknown(command);
                break;
        }
    }

    private void ReportUnknown(ZplCommand command)
    {
        if (command.First == '\0')
        {
            return;
        }

        CommandEntry? entry = CommandCatalog.Lookup(command.Tilde, command.First, command.Second);
        Warn(WarningKind.Unsupported, command, entry != null && entry.Support == CommandSupport.Unsupported ? entry.Description : "unknown command");
    }

    private char ReadOrientation(int index, char fallback)
    {
        char value = parameters.Letter(index, '\0');
        return value == 'N' || value == 'R' || value == 'I' || value == 'B' ? value : fallback;
    }

    private bool IsReservedPrefix(char c)
    {
        return char.IsLetterOrDigit(c) || char.IsWhiteSpace(c) || char.IsControl(c) || c == scanner.FormatPrefix || c == scanner.ControlPrefix || c == parameters.Delimiter;
    }

    private void ChangePrefix(ZplCommand command, bool format)
    {
        ReadOnlySpan<char> text = input.AsSpan(command.ParameterStart, command.ParameterLength).TrimStart();
        if (text.Length == 0)
        {
            return;
        }

        char value = text[0];
        if (IsReservedPrefix(value))
        {
            Warn(WarningKind.ClampedValue, command, "the character cannot be used as a command prefix and was ignored");
            return;
        }

        if (format)
        {
            scanner.SetFormatPrefix(value);
        }
        else
        {
            scanner.SetControlPrefix(value);
        }
    }

    private void ChangeDelimiter(ZplCommand command)
    {
        ReadOnlySpan<char> text = input.AsSpan(command.ParameterStart, command.ParameterLength).TrimStart();
        if (text.Length == 0)
        {
            return;
        }

        char value = text[0];
        if (IsReservedPrefix(value))
        {
            Warn(WarningKind.ClampedValue, command, "the character cannot be used as a delimiter and was ignored");
            return;
        }

        parameters.Delimiter = value;
    }

    private void SetFieldData(ZplCommand command)
    {
        if (command.ParameterLength > options.MaxFieldDataLength)
        {
            throw new ZplLimitException("MaxFieldDataLength", "A field is longer than the configured limit.");
        }

        field.Data = input.Substring(command.ParameterStart, command.ParameterLength);
    }

    private void ReadSerialNumber(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
        ReadOnlySpan<char> value = parameters.Raw(0);
        if (value.Length > options.MaxFieldDataLength)
        {
            throw new ZplLimitException("MaxFieldDataLength", "A field is longer than the configured limit.");
        }

        field.Data = value.ToString();
    }

    private void ReadClockIndicators(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
        field.ClockPrimary = FirstCharacter(0, '%');
        field.ClockSecondary = FirstCharacter(1, '{');
        field.ClockTertiary = FirstCharacter(2, '#');
    }

    private char FirstCharacter(int index, char fallback)
    {
        ReadOnlySpan<char> part = parameters.Trimmed(index);
        return part.Length > 0 ? part[0] : fallback;
    }

    private void ReadClockOffset(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 8);
        int[] target = parameters.Int(0, 2, 2, 3) == 3 ? settings.TertiaryOffset : settings.SecondaryOffset;
        for (int i = 0; i < 6; i++)
        {
            target[i] = parameters.Int(i + 1, 0, -100_000, 100_000);
        }
    }

    private void ReadBlock(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 6);
        char justify = parameters.Letter(3, 'L');
        field.Block = new BlockSpec
        {
            Width = Dots(0, 0, 0, DimensionLimit),
            MaxLines = parameters.Int(1, 1, 1, 1000),
            LineSpacing = Dots(2, 0, -2000, 2000),
            Justify = justify == 'C' || justify == 'R' || justify == 'J' ? justify : 'L',
            HangingIndent = Dots(4, 0, 0, DimensionLimit),
        };
    }

    private void ReadTextBlock(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
        char orientation = ReadOrientation(0, '\0');
        if (orientation != '\0')
        {
            field.FontOrientation = orientation;
        }

        int width = Dots(1, 0, 0, DimensionLimit);
        int height = Dots(2, 0, 0, DimensionLimit);
        int fontHeight = field.FontName != '\0' && field.FontHeight > 0 ? field.FontHeight : settings.DefaultFontHeight;
        field.Block = new BlockSpec
        {
            Width = width,
            MaxLines = height > 0 ? Math.Clamp(height / Math.Max(1, fontHeight), 1, 1000) : 1000,
            LineSpacing = 0,
            Justify = 'L',
            HangingIndent = 0,
        };
    }

    private static bool IsFontName(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z');
    }

    private char ResolveFontLetter(char font, ZplCommand command)
    {
        if (!IsFontName(font))
        {
            return settings.DefaultFont;
        }

        if (settings.FontAliases.TryGetValue(font, out string? reference))
        {
            if (textEngine.TryResolveFont(reference, out char resolved) && resolved != '\0')
            {
                return resolved;
            }

            Warn(WarningKind.UnsupportedFont, command, "the font file " + reference + " assigned to " + font + " cannot be loaded; the built-in font is used");
        }

        if (textEngine.SupportsFont(font))
        {
            return font;
        }

        Warn(WarningKind.UnsupportedFont, command, "font " + font + " is not available; font 0 is used");
        return '0';
    }

    private void ReadDefaultFont(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
        char font = parameters.Letter(0, settings.DefaultFont);
        if (IsFontName(font))
        {
            settings.DefaultFont = ResolveFontLetter(font, command);
        }

        if (parameters.Has(1))
        {
            settings.DefaultFontHeight = Dots(1, settings.DefaultFontHeight, 1, DimensionLimit);
            settings.DefaultFontWidth = Dots(2, 0, 0, DimensionLimit);
        }
    }

    private void ReadFieldFont(ZplCommand command)
    {
        ReadOnlySpan<char> raw = input.AsSpan(command.ParameterStart, command.ParameterLength);
        bool userFont = raw.Length > 0 && raw[0] == '@';
        char font = raw.Length > 0 ? char.ToUpperInvariant(raw[0]) : '\0';

        char orientation = raw.Length > 1 ? char.ToUpperInvariant(raw[1]) : '\0';
        field.FontOrientation = orientation == 'N' || orientation == 'R' || orientation == 'I' || orientation == 'B' ? orientation : '\0';

        int comma = raw.IndexOf(parameters.Delimiter);
        if (userFont)
        {
            ReadUserFont(command, comma);
            return;
        }

        field.FontName = IsFontName(font) ? ResolveFontLetter(font, command) : settings.DefaultFont;
        if (comma < 0)
        {
            field.FontHeight = 0;
            field.FontWidth = 0;
            return;
        }

        parameters.Load(input, command.ParameterStart + comma + 1, command.ParameterLength - comma - 1, 2);
        field.FontHeight = Dots(0, 0, 0, DimensionLimit);
        field.FontWidth = Dots(1, 0, 0, DimensionLimit);
    }

    private void ReadUserFont(ZplCommand command, int comma)
    {
        field.FontHeight = 0;
        field.FontWidth = 0;
        string reference = string.Empty;
        if (comma >= 0)
        {
            parameters.Load(input, command.ParameterStart + comma + 1, command.ParameterLength - comma - 1, 3);
            field.FontHeight = Dots(0, 0, 0, DimensionLimit);
            field.FontWidth = Dots(1, 0, 0, DimensionLimit);
            reference = parameters.Trimmed(2).ToString();
        }

        if (reference.Length > 0 && textEngine.TryResolveFont(reference, out char resolved) && resolved != '\0')
        {
            field.FontName = resolved;
            return;
        }

        Warn(WarningKind.UnsupportedFont, command, "the font file " + (reference.Length > 0 ? reference : "(none)") + " cannot be loaded; font 0 is used");
        field.FontName = '0';
    }

    private void ReadFontAlias(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 3);
        char alias = parameters.Letter(0, '\0');
        string reference = parameters.Trimmed(1).ToString();
        if (!IsFontName(alias) || reference.Length == 0)
        {
            Warn(WarningKind.ClampedValue, command, "the font alias is not valid and was ignored");
            return;
        }

        if (reference.Length > 64)
        {
            reference = reference.Substring(0, 64);
        }

        settings.FontAliases[alias] = reference;
    }

    private void ReadCharacterSet(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 16);
        settings.CodePage = parameters.Int(0, 0, 0, 65_535);
        settings.Utf8 = settings.CodePage == 28 || ZplCodePages.IsDoubleByteAsian(settings.CodePage);
        settings.Remap = null;
        if (ZplCodePages.IsDoubleByteAsian(settings.CodePage))
        {
            Warn(WarningKind.Unsupported, command, "the double-byte Asian character set " + settings.CodePage + " is not available; UTF-8 is used");
        }

        var pairs = new List<int>();
        for (int i = 1; i + 1 < parameters.Count && pairs.Count < ByteRemap.MaxPairs * 2; i += 2)
        {
            int source = parameters.Int(i, -1, 0, 255);
            int destination = parameters.Int(i + 1, -1, 0, 255);
            if (source >= 0 && destination >= 0 && source != 32)
            {
                pairs.Add(source);
                pairs.Add(destination);
            }
        }

        if (pairs.Count > 0 && ZplCodePages.SupportsRemap(settings.CodePage))
        {
            settings.Remap = ByteRemap.FromPairs(pairs.ToArray());
        }
    }

    private void ReadBox(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 6);
        int thickness = Dots(2, 1, 1, DimensionLimit);
        int width = Dots(0, thickness, 0, DimensionLimit);
        int height = Dots(1, thickness, 0, DimensionLimit);
        field.Box = new BoxSpec
        {
            Width = width == 0 ? thickness : width,
            Height = height == 0 ? thickness : height,
            Thickness = thickness,
            White = parameters.Letter(3, 'B') == 'W',
            Rounding = parameters.Int(4, 0, 0, 8),
        };
    }

    private void ReadShape(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 6);
        if (command.Id == CommandId.GraphicCircle)
        {
            int diameter = Dots(0, 3, 3, 4095);
            field.Shape = new ShapeSpec
            {
                Kind = ShapeKind.Circle,
                Width = diameter,
                Height = diameter,
                Thickness = Dots(1, 1, 1, 4095),
                White = parameters.Letter(2, 'B') == 'W',
            };
            return;
        }

        int thickness = Dots(2, 1, 1, DimensionLimit);
        int width = Dots(0, thickness, 0, DimensionLimit);
        int height = Dots(1, thickness, 0, DimensionLimit);
        ShapeKind kind = ShapeKind.Ellipse;
        if (command.Id == CommandId.GraphicDiagonal)
        {
            kind = parameters.Letter(4, 'R') == 'L' ? ShapeKind.DiagonalLeft : ShapeKind.DiagonalRight;
        }

        field.Shape = new ShapeSpec
        {
            Kind = kind,
            Width = width == 0 ? thickness : width,
            Height = height == 0 ? thickness : height,
            Thickness = thickness,
            White = parameters.Letter(3, 'B') == 'W',
        };
    }

    private void ReadGraphic(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 5);
        char format = parameters.Letter(0, 'A');
        long total = parameters.Int(2, 0, 0, int.MaxValue);
        long rowBytes = parameters.Int(3, 0, 0, int.MaxValue);
        ReadOnlySpan<char> data = parameters.Raw(4);
        if (format == 'C')
        {
            Warn(WarningKind.InvalidData, command, "compressed binary graphics are decoded as plain binary");
        }

        field.Graphic = GraphicFieldDecoder.Decode(format, total, rowBytes, data, options.MaxGraphicBytes, budget, (kind, message) => Warn(kind, command, message));
    }

    private void ReadDownloadGraphic(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
        string name = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.GraphicExtension);
        long total = parameters.Int(1, 0, 0, int.MaxValue);
        long rowBytes = parameters.Int(2, 0, 0, int.MaxValue);
        MonoMask? mask = GraphicFieldDecoder.Decode('A', total, rowBytes, parameters.Raw(3), options.MaxGraphicBytes, budget, (kind, message) => Warn(kind, command, message));
        if (mask == null)
        {
            Warn(WarningKind.InvalidData, command, "the graphic data is empty or invalid and nothing was stored");
            return;
        }

        if (!stored.TryStoreGraphic(name, mask, out string failure))
        {
            Warn(WarningKind.LimitedOutput, command, failure);
        }
    }

    private void ReadRecall(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 4);
        bool recall = command.Id == CommandId.RecallGraphic;
        field.Recall = new RecallSpec
        {
            Name = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.GraphicExtension),
            Command = command.Name,
            Position = positionBase + command.Position,
            MagnificationX = recall ? parameters.Int(1, 1, 1, 10) : 1,
            MagnificationY = recall ? parameters.Int(2, 1, 1, 10) : 1,
        };
    }

    private void LoadImage(ZplCommand command)
    {
        parameters.Load(input, command.ParameterStart, command.ParameterLength, 2);
        string name = StoredObjects.NormalizeName(parameters.Trimmed(0).ToString(), StoredObjects.GraphicExtension);
        if (!stored.TryGetGraphic(name, out MonoMask? mask))
        {
            Warn(WarningKind.MissingStoredObject, command, "no graphic named " + name + " is stored");
            return;
        }

        var space = new LocalSpace(canvas!, 0, 0, 0, 0, Rotation.None);
        space.Blit(mask, 0, 0, DrawMode.Set);
    }

    private void ReadBarcode(ZplCommand command)
    {
        BarcodeCommandSpec? spec = BarcodeCommands.Find(command.First, command.Second);
        if (spec == null)
        {
            return;
        }

        parameters.Load(input, command.ParameterStart, command.ParameterLength, 12);
        int count = Math.Max(spec.Names.Length, parameters.Count);
        var values = new string[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = parameters.Trimmed(i).ToString();
        }

        int orientationIndex = spec.IndexOf("orientation");
        int heightIndex = FirstIndex(spec, "height", "rowHeight", "moduleHeight");
        int interpretationIndex = spec.IndexOf("interpretation");
        int aboveIndex = spec.IndexOf("above");
        int checkIndex = spec.IndexOf("check");
        int modeIndex = spec.IndexOf("mode");
        int modelIndex = spec.IndexOf("model");
        int magnificationIndex = spec.IndexOf("magnification");

        char mode = modeIndex >= 0 ? parameters.Letter(modeIndex, 'N') : 'N';
        if (spec.Symbology == BarcodeSymbology.Code128 && mode != 'U' && mode != 'A' && mode != 'D')
        {
            mode = 'N';
        }

        field.Barcode = new BarcodeSpec
        {
            Symbology = spec.Symbology,
            Command = command.Name,
            Position = positionBase + command.Position,
            Names = spec.Names,
            Parameters = values,
            Orientation = orientationIndex >= 0 ? ReadOrientation(orientationIndex, '\0') : '\0',
            Height = heightIndex >= 0 ? Dots(heightIndex, 0, 0, options.MaxHeightDots) : 0,
            Interpretation = interpretationIndex >= 0 ? parameters.YesNo(interpretationIndex, spec.Symbology != BarcodeSymbology.Postnet && spec.Symbology != BarcodeSymbology.Planet) : spec.Symbology != BarcodeSymbology.QrCode,
            InterpretationAbove = aboveIndex >= 0 && parameters.YesNo(aboveIndex, false),
            Check = checkIndex >= 0 && parameters.YesNo(checkIndex, false),
            Mode = mode,
            Model = modelIndex >= 0 ? parameters.Int(modelIndex, 2, 1, 2) : 2,
            Magnification = magnificationIndex >= 0 ? parameters.Int(magnificationIndex, DefaultMagnification(spec.Symbology), 1, 10) : 0,
        };
    }

    private int DefaultMagnification(BarcodeSymbology symbology)
    {
        if (symbology != BarcodeSymbology.Aztec && symbology != BarcodeSymbology.QrCode)
        {
            return 1;
        }

        return options.Dpmm >= 24 ? 6 : options.Dpmm >= 12 ? 3 : options.Dpmm >= 8 ? 2 : 1;
    }

    private static int FirstIndex(BarcodeCommandSpec spec, string first, string second, string third)
    {
        int index = spec.IndexOf(first);
        if (index < 0)
        {
            index = spec.IndexOf(second);
        }

        return index >= 0 ? index : spec.IndexOf(third);
    }
}
