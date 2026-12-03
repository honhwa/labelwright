using System.Collections.Generic;

namespace Labelwright.Zpl;

internal sealed class WarningSink
{
    private readonly List<RenderWarning> warnings = new List<RenderWarning>();
    private readonly int limit;
    private bool truncated;

    public WarningSink(int limit)
    {
        this.limit = limit;
    }

    public IReadOnlyList<RenderWarning> Items => warnings;

    public void Add(WarningKind kind, string command, int position, string message)
    {
        if (warnings.Count < limit)
        {
            warnings.Add(new RenderWarning(kind, command, position, Truncate(message)));
            return;
        }

        if (!truncated)
        {
            truncated = true;
            warnings.Add(new RenderWarning(WarningKind.LimitedOutput, "", position, "Further warnings were dropped because the configured warning limit was reached."));
        }
    }

    private static string Truncate(string message)
    {
        return message.Length <= 200 ? message : message.Substring(0, 200);
    }
}
