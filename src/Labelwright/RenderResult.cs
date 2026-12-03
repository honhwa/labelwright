using System.Collections.Generic;

namespace Labelwright;

public sealed class RenderResult
{
    internal RenderResult(IReadOnlyList<LabelImage> labels, IReadOnlyList<RenderWarning> warnings)
    {
        Labels = labels;
        Warnings = warnings;
    }

    public IReadOnlyList<LabelImage> Labels { get; }

    public IReadOnlyList<RenderWarning> Warnings { get; }
}
