using System.Threading;

namespace Labelwright.Drawing;

internal sealed class WorkBudget
{
    private readonly CancellationToken cancellationToken;
    private long remaining;

    public WorkBudget(long total, CancellationToken cancellationToken = default)
    {
        remaining = total;
        this.cancellationToken = cancellationToken;
    }

    public void Spend(long units)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (units <= 0)
        {
            return;
        }

        remaining -= units;
        if (remaining < 0)
        {
            throw new ZplLimitException("MaxWorkUnits", "The configured total work limit was exceeded.");
        }
    }
}
