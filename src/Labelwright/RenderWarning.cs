namespace Labelwright;

public enum WarningKind
{
    Unsupported,
    IgnoredPrinterControl,
    ClampedValue,
    MissingStoredObject,
    UnsupportedFont,
    UnsupportedBarcode,
    InvalidData,
    LimitedOutput,
}

public sealed class RenderWarning
{
    public RenderWarning(WarningKind kind, string command, int position, string message)
    {
        Kind = kind;
        Command = command;
        Position = position;
        Message = message;
    }

    public WarningKind Kind { get; }

    public string Command { get; }

    public int Position { get; }

    public string Message { get; }

    public override string ToString()
    {
        return $"{Kind} {Command} at {Position}: {Message}";
    }
}
