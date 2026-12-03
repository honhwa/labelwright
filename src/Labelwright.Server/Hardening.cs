using System;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Server;

internal static class Hardening
{
    public static void AddRateLimits(IServiceCollection services, ServerSettings settings)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retry))
                {
                    context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                return new ValueTask(Endpoints.Problem(StatusCodes.Status429TooManyRequests, "Too many requests", "Retry later.").ExecuteAsync(context.HttpContext));
            };

            PartitionedRateLimiter<HttpContext> concurrency = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsRenderPath(context))
                {
                    return RateLimitPartition.GetNoLimiter("open");
                }

                return RateLimitPartition.GetConcurrencyLimiter("render", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = settings.MaxConcurrency,
                    QueueLimit = settings.QueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            PartitionedRateLimiter<HttpContext> perClient = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (!IsRenderPath(context) || settings.RateLimitPerMinute <= 0)
                {
                    return RateLimitPartition.GetNoLimiter("open");
                }

                return RateLimitPartition.GetFixedWindowLimiter(ClientKey(context, settings), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.RateLimitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(perClient, concurrency);
        });
    }

    public static string ClientKey(HttpContext context, ServerSettings settings)
    {
        if (settings.TrustedProxyHeader.Length > 0)
        {
            string? forwarded = context.Request.Headers[settings.TrustedProxyHeader].ToString();
            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                int comma = forwarded.IndexOf(',');
                string first = (comma >= 0 ? forwarded.Substring(0, comma) : forwarded).Trim();
                if (first.Length > 0 && first.Length <= 64)
                {
                    return first;
                }
            }
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    public static void UseSecurityHeaders(WebApplication app, ServerSettings settings)
    {
        bool cors = settings.CorsOrigins.Length > 0;
        app.Use((context, next) =>
        {
            IHeaderDictionary headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            headers["Cross-Origin-Resource-Policy"] = cors ? "cross-origin" : "same-origin";
            headers["Cache-Control"] = "no-store";
            return next(context);
        });
    }

    private static bool IsRenderPath(HttpContext context)
    {
        return context.Request.Path.StartsWithSegments("/v1");
    }
}
