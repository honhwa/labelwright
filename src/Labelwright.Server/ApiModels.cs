using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Server;

public sealed class LabelDto
{
    public int Index { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public string Png { get; init; } = string.Empty;
}

public sealed class WarningDto
{
    public string Kind { get; init; } = string.Empty;

    public string Command { get; init; } = string.Empty;

    public int Position { get; init; }

    public string Message { get; init; } = string.Empty;
}

public sealed class RenderResponse
{
    public List<LabelDto> Labels { get; init; } = new List<LabelDto>();

    public List<WarningDto> Warnings { get; init; } = new List<WarningDto>();
}

public sealed class ProblemDto
{
    public string Type { get; init; } = "about:blank";

    public string Title { get; init; } = string.Empty;

    public int Status { get; init; }

    public string? Detail { get; init; }
}

public sealed class LimitsDto
{
    public int MaxBodyBytes { get; init; }

    public int TimeoutMilliseconds { get; init; }

    public int MaxConcurrency { get; init; }

    public int RateLimitPerMinute { get; init; }

    public int MaxLabels { get; init; }

    public int MaxWidthDots { get; init; }

    public int MaxHeightDots { get; init; }
}

public sealed class InfoDto
{
    public string Name { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public LimitsDto Limits { get; init; } = new LimitsDto();
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RenderResponse))]
[JsonSerializable(typeof(ProblemDto))]
[JsonSerializable(typeof(InfoDto))]
internal sealed partial class ApiJson : JsonSerializerContext
{
}
