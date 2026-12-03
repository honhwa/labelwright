namespace Labelwright.Zpl;

internal readonly struct ZplCommand
{
    public ZplCommand(CommandId id, int parameterStart, int parameterLength, int position, char first, char second, bool tilde)
    {
        Id = id;
        ParameterStart = parameterStart;
        ParameterLength = parameterLength;
        Position = position;
        First = first;
        Second = second;
        Tilde = tilde;
    }

    public CommandId Id { get; }

    public int ParameterStart { get; }

    public int ParameterLength { get; }

    public int Position { get; }

    public char First { get; }

    public char Second { get; }

    public bool Tilde { get; }

    public string Name
    {
        get
        {
            string prefix = Tilde ? "~" : "^";
            if (First == '\0')
            {
                return prefix;
            }

            return Second == '\0' ? prefix + First : prefix + First + Second;
        }
    }
}
