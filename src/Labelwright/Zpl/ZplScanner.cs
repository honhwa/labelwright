using System;

namespace Labelwright.Zpl;

internal struct ZplScanner
{
    private readonly string text;
    private int position;
    private char formatPrefix;
    private char controlPrefix;

    public ZplScanner(string text)
    {
        this.text = text;
        position = 0;
        formatPrefix = '^';
        controlPrefix = '~';
    }

    public char FormatPrefix => formatPrefix;

    public char ControlPrefix => controlPrefix;

    public void SetFormatPrefix(char value)
    {
        formatPrefix = value;
    }

    public void SetControlPrefix(char value)
    {
        controlPrefix = value;
    }

    public bool Next(out ZplCommand command)
    {
        command = default;
        while (position < text.Length)
        {
            char current = text[position];
            if (current == formatPrefix || (current == controlPrefix && position + 1 < text.Length && IsAsciiLetter(text[position + 1])))
            {
                break;
            }

            position++;
        }

        if (position >= text.Length)
        {
            return false;
        }

        int commandPosition = position;
        bool tilde = text[position] == controlPrefix && controlPrefix != formatPrefix;
        position++;
        CommandId id = CommandId.Unknown;
        char first = '\0';
        char second = '\0';
        int parameterStart = position;

        if (position < text.Length && text[position] != formatPrefix)
        {
            first = ToUpper(text[position]);
            if (!tilde && first == 'A')
            {
                id = CommandId.Font;
                parameterStart = position + 1;
            }
            else if (position + 1 < text.Length && text[position + 1] != formatPrefix)
            {
                second = ToUpper(text[position + 1]);
                parameterStart = position + 2;
                CommandEntry? entry = CommandCatalog.Lookup(tilde, first, second);
                if (entry != null)
                {
                    id = entry.Id;
                }
            }
            else
            {
                parameterStart = position + 1;
            }
        }

        int end = parameterStart;
        if (id == CommandId.ChangeCaret || id == CommandId.ChangeTilde || id == CommandId.ChangeDelimiter)
        {
            int limit = Math.Min(parameterStart + 1, text.Length);
            while (end < limit && text[end] != formatPrefix)
            {
                end++;
            }

            position = end;
            command = new ZplCommand(id, parameterStart, end - parameterStart, commandPosition, first, second, tilde);
            return true;
        }

        bool controlEndsParameters = id != CommandId.FieldData && id != CommandId.FieldComment;
        while (end < text.Length)
        {
            char current = text[end];
            if (current == formatPrefix)
            {
                break;
            }

            if (controlEndsParameters && current == controlPrefix && end + 1 < text.Length && IsAsciiLetter(text[end + 1]))
            {
                break;
            }

            end++;
        }

        position = end;
        command = new ZplCommand(id, parameterStart, end - parameterStart, commandPosition, first, second, tilde);
        return true;
    }

    private static bool IsAsciiLetter(char c)
    {
        return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
    }

    private static char ToUpper(char c)
    {
        return c >= 'a' && c <= 'z' ? (char)(c - 32) : c;
    }
}
