using System;

namespace Labelwright;

public sealed class ZplLimitException : Exception
{
    public ZplLimitException(string limitName, string message)
        : base(message)
    {
        LimitName = limitName;
    }

    public string LimitName { get; }
}
