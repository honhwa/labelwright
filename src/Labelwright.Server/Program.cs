using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Server;

public partial class Program
{
    public static void Main(string[] args)
    {
        WebApplication app = Build(args, ServerSettings.FromEnvironment(), null);
        app.Run();
    }

    public static WebApplication Build(string[] args, ServerSettings settings, Action<WebApplicationBuilder>? configure)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Routing", LogLevel.Warning);

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = settings.MaxBodyBytes + 1024;
            kestrel.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
            kestrel.Limits.MaxRequestHeaderCount = 50;
            kestrel.Limits.MaxRequestLineSize = settings.MaxRequestLineBytes;
            kestrel.Limits.MaxConcurrentConnections = settings.MaxConnections;
            kestrel.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(30);
            kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            kestrel.Limits.MinRequestBodyDataRate = new Microsoft.AspNetCore.Server.Kestrel.Core.MinDataRate(2048, TimeSpan.FromSeconds(5));
            kestrel.Limits.MinResponseDataRate = new Microsoft.AspNetCore.Server.Kestrel.Core.MinDataRate(240, TimeSpan.FromSeconds(10));
        });

        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")))
        {
            builder.WebHost.UseUrls("http://0.0.0.0:8080");
        }

        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton<IRenderEngine, DefaultRenderEngine>();
        Hardening.AddRateLimits(builder.Services, settings);

        if (settings.CorsOrigins.Length > 0)
        {
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
            {
                if (Array.IndexOf(settings.CorsOrigins, "*") >= 0)
                {
                    policy.AllowAnyOrigin();
                }
                else
                {
                    policy.WithOrigins(settings.CorsOrigins);
                }

                policy.WithMethods("GET", "POST").WithHeaders("Accept", "Content-Type").WithExposedHeaders("X-Total-Count", "X-Warnings-Count");
            }));
        }

        configure?.Invoke(builder);

        WebApplication app = builder.Build();

        app.UseExceptionHandler(handler => handler.Run(context =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            return Server.Endpoints.Problem(StatusCodes.Status500InternalServerError, "Internal error", null).ExecuteAsync(context);
        }));
        Hardening.UseSecurityHeaders(app, settings);
        if (settings.CorsOrigins.Length > 0)
        {
            app.UseCors();
        }

        app.Use((context, next) => Server.Endpoints.PrefetchBody(context, settings, next));
        app.UseRateLimiter();
        Server.Endpoints.Map(app, settings);
        return app;
    }
}
