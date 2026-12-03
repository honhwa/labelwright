using System;
using System.Threading;

namespace Labelwright.Drawing;

internal sealed class WorkBudget
{
    [ThreadStatic]
    private static WorkBudget? current;

    private readonly CancellationToken cancellationToken;
    private readonly long deadlineTicks;
    private long remaining;

    public WorkBudget(long total, CancellationToken cancellationToken = default, TimeSpan? maxDuration = null)
    {
        remaining = total;
        this.cancellationToken = cancellationToken;
        deadlineTicks = maxDuration is TimeSpan duration && duration > TimeSpan.Zero && duration < TimeSpan.FromDays(1)
            ? Environment.TickCount64 + (long)duration.TotalMilliseconds
            : long.MaxValue;
    }

    public static WorkBudget? Current => current;

    public static WorkBudget? Enter(WorkBudget budget)
    {
        WorkBudget? previous = current;
        current = budget;
        return previous;
    }

    public static void Leave(WorkBudget? previous)
    {
        current = previous;
    }

    public void Spend(long units)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (deadlineTicks != long.MaxValue && Environment.TickCount64 > deadlineTicks)
        {
            throw new ZplLimitException("MaxRenderTime", "The configured render time limit was exceeded.");
        }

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
