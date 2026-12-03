using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Labelwright;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Server;

namespace Labelwright.Server.Tests;

internal sealed class SlowEngine : IRenderEngine
{
    public RenderResult Render(string zpl, RenderOptions options, CancellationToken cancellationToken)
    {
        Task.Delay(Timeout.Infinite, cancellationToken).GetAwaiter().GetResult();
        throw new InvalidOperationException();
    }
}

internal sealed class ServerHarness : IAsyncDisposable
{
    private readonly WebApplication app;

    private ServerHarness(WebApplication app, HttpClient client)
    {
        this.app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public static async Task<ServerHarness> StartAsync(ServerSettings? settings = null, IRenderEngine? engine = null)
    {
        WebApplication app = Program.Build(Array.Empty<string>(), settings ?? new ServerSettings(), builder =>
        {
            builder.WebHost.UseTestServer();
            if (engine != null)
            {
                builder.Services.AddSingleton(engine);
            }
        });
        await app.StartAsync();
        return new ServerHarness(app, app.GetTestClient());
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
