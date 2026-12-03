using System;
using System.Net;
using System.Net.Sockets;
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
            string forwarded = context.Request.Headers[settings.TrustedProxyHeader].ToString().Trim();
            if (forwarded.Length > 0 && forwarded.Length <= 64 && IPAddress.TryParse(forwarded, out IPAddress? parsed))
            {
                return Normalize(parsed);
            }
        }

        IPAddress? remote = context.Connection.RemoteIpAddress;
        return remote == null ? "unknown" : Normalize(remote);
    }

    public static string Normalize(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        byte[] bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString() + "/64";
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
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
            return next(context);
        });
    }

    private static bool IsRenderPath(HttpContext context)
    {
        return context.Request.Path.StartsWithSegments("/v1");
    }
}
