using System;
using System.Collections.Generic;
using System.Globalization;

namespace Server;

public sealed class ServerSettings
{
    public const string Prefix = "LABELWRIGHT_";

    public int MaxBodyBytes { get; init; } = 256 * 1024;

    public int TimeoutMilliseconds { get; init; } = 2000;

    public int MaxConcurrency { get; init; } = Math.Max(1, Environment.ProcessorCount);

    public int BodyTimeoutMilliseconds { get; init; } = 5000;

    public int QueueLimit { get; init; } = 8;

    public int RateLimitPerMinute { get; init; } = 120;

    public string TrustedProxyHeader { get; init; } = string.Empty;

    public string[] CorsOrigins { get; init; } = Array.Empty<string>();

    public int MaxLabels { get; init; } = 20;

    public int MaxWidthDots { get; init; } = 4096;

    public int MaxHeightDots { get; init; } = 8192;

    public long MaxTotalPixels { get; init; } = 16_000_000;

    public int MaxConnections { get; init; } = 1000;

    public int MaxRequestLineBytes { get; init; } = 16 * 1024;

    public static ServerSettings FromEnvironment()
    {
        return From(name => Environment.GetEnvironmentVariable(Prefix + name));
    }

    public static ServerSettings From(Func<string, string?> read)
    {
        var defaults = new ServerSettings();
        return new ServerSettings
        {
            MaxBodyBytes = Int(read("MAX_BODY_BYTES"), defaults.MaxBodyBytes, 1024, 64 * 1024 * 1024),
            TimeoutMilliseconds = Int(read("TIMEOUT_MS"), defaults.TimeoutMilliseconds, 50, 120_000),
            MaxConcurrency = Int(read("MAX_CONCURRENCY"), defaults.MaxConcurrency, 1, 1024),
            BodyTimeoutMilliseconds = Int(read("BODY_TIMEOUT_MS"), defaults.BodyTimeoutMilliseconds, 50, 120_000),
            QueueLimit = Int(read("QUEUE_LIMIT"), defaults.QueueLimit, 0, 10_000),
            RateLimitPerMinute = Int(read("RATE_LIMIT_PER_MINUTE"), defaults.RateLimitPerMinute, 0, 1_000_000),
            TrustedProxyHeader = (read("TRUSTED_PROXY_HEADER") ?? string.Empty).Trim(),
            CorsOrigins = Split(read("CORS_ORIGINS")),
            MaxLabels = Int(read("MAX_LABELS"), defaults.MaxLabels, 1, 1000),
            MaxWidthDots = Int(read("MAX_WIDTH_DOTS"), defaults.MaxWidthDots, 1, 65_535),
            MaxHeightDots = Int(read("MAX_HEIGHT_DOTS"), defaults.MaxHeightDots, 1, 65_535),
            MaxTotalPixels = Int(read("MAX_TOTAL_PIXELS"), (int)defaults.MaxTotalPixels, 1, int.MaxValue),
            MaxConnections = Int(read("MAX_CONNECTIONS"), defaults.MaxConnections, 1, 1_000_000),
            MaxRequestLineBytes = Int(read("MAX_REQUEST_LINE_BYTES"), defaults.MaxRequestLineBytes, 1024, 1024 * 1024),
        };
    }

    private static int Int(string? value, int fallback, int min, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return fallback;
        }

        return Math.Clamp(parsed, min, max);
    }

    private static string[] Split(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (string part in value.Split(','))
        {
            string trimmed = part.Trim();
            if (trimmed.Length > 0)
            {
                result.Add(trimmed);
            }
        }

        return result.ToArray();
    }
}
