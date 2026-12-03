using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Labelwright;
using Server;
using Xunit;

namespace Labelwright.Server.Tests;

public class ServerTests
{
    private const string Simple = "^XA^FO20,20^A0N,40,40^FDHello^FS^XZ";

    private const string TwoLabels = "^XA^FO20,20^A0N,40,40^FDOne^FS^XZ^XA^FO20,20^GB200,200,10^FS^XZ";

    private static StringContent Body(string zpl)
    {
        return new StringContent(zpl, Encoding.UTF8, "text/plain");
    }

    private static HttpRequestMessage Post(string url, string zpl, string? accept = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = Body(zpl) };
        if (accept != null)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        }

        return request;
    }

    private static bool IsPng(byte[] bytes)
    {
        return bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G';
    }

    [Fact]
    public async Task HealthEndpointAnswers()
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RootReportsNameVersionAndLimits()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { MaxBodyBytes = 1234 });
        using JsonDocument document = JsonDocument.Parse(await server.Client.GetStringAsync("/"));
        Assert.False(string.IsNullOrEmpty(document.RootElement.GetProperty("name").GetString()));
        Assert.False(string.IsNullOrEmpty(document.RootElement.GetProperty("version").GetString()));
        Assert.Equal(1234, document.RootElement.GetProperty("limits").GetProperty("maxBodyBytes").GetInt32());
    }

    [Fact]
    public async Task RenderReturnsAPngByDefault()
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render?dpmm=8&width=4in&height=2in", Simple));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.True(IsPng(await response.Content.ReadAsByteArrayAsync()));
        Assert.Equal("0", response.Headers.GetValues("X-Warnings-Count").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task RenderReturnsJsonWithEveryLabelAndTheWarnings()
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render?dpmm=12", TwoLabels + "^XA^FO0,0^BFN^FDx^FS^XZ", "application/json"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement labels = document.RootElement.GetProperty("labels");
        Assert.Equal(3, labels.GetArrayLength());
        Assert.True(IsPng(Convert.FromBase64String(labels[0].GetProperty("png").GetString()!)));
        Assert.True(labels[0].GetProperty("width").GetInt32() > 0);
        Assert.Contains(document.RootElement.GetProperty("warnings").EnumerateArray(), w => w.GetProperty("kind").GetString() == "UnsupportedBarcode");
    }

    [Fact]
    public async Task IndexSelectsTheLabel()
    {
        await using var server = await ServerHarness.StartAsync();
        byte[] first = await (await server.Client.SendAsync(Post("/v1/render?index=0", TwoLabels))).Content.ReadAsByteArrayAsync();
        byte[] second = await (await server.Client.SendAsync(Post("/v1/render?index=1", TwoLabels))).Content.ReadAsByteArrayAsync();
        Assert.NotEqual(first, second);
        HttpResponseMessage missing = await server.Client.SendAsync(Post("/v1/render?index=5", TwoLabels));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task LabelaryRouteMatchesTheNativeRoute()
    {
        await using var server = await ServerHarness.StartAsync();
        byte[] native = await (await server.Client.SendAsync(Post("/v1/render?dpmm=8&width=4in&height=6in", Simple))).Content.ReadAsByteArrayAsync();
        HttpResponseMessage labelary = await server.Client.SendAsync(Post("/v1/printers/8dpmm/labels/4x6/0/", Simple));
        Assert.Equal(HttpStatusCode.OK, labelary.StatusCode);
        Assert.Equal(native, await labelary.Content.ReadAsByteArrayAsync());
        Assert.Equal("1", labelary.Headers.GetValues("X-Total-Count").Single());
        HttpResponseMessage withoutSlash = await server.Client.SendAsync(Post("/v1/printers/8dpmm/labels/4x6/0", Simple));
        Assert.Equal(native, await withoutSlash.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task LabelaryGetFormTakesTheZplFromThePath()
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.GetAsync("/v1/printers/12dpmm/labels/2x1/0/" + Uri.EscapeDataString("^XA^FO10,10^A0N,30,30^FDHi^FS^XZ"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(IsPng(await response.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task OversizedBodiesAreRejectedWithAProblem()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { MaxBodyBytes = 2048 });
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render", "^XA^FD" + new string('a', 5000) + "^FS^XZ"));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ChunkedOversizedBodiesAreRejectedToo()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { MaxBodyBytes = 2048 });
        var request = new HttpRequestMessage(HttpMethod.Post, "/v1/render") { Content = new StreamContent(new System.IO.MemoryStream(Encoding.UTF8.GetBytes(new string('a', 6000)))) };
        request.Headers.TransferEncodingChunked = true;
        HttpResponseMessage response = await server.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task SlowRendersAreCutOffByTheTimeout()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { TimeoutMilliseconds = 100 }, new SlowEngine());
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render", Simple));
        Assert.Equal(HttpStatusCode.RequestTimeout, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task LibraryLimitsBecomeUnprocessableEntity()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { MaxLabels = 1 });
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render", TwoLabels));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.DoesNotContain("   at ", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ClientsAreRateLimited()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { RateLimitPerMinute = 3 });
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await server.Client.SendAsync(Post("/v1/render", Simple))).StatusCode);
        }

        HttpResponseMessage limited = await server.Client.SendAsync(Post("/v1/render", Simple));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.OK, (await server.Client.GetAsync("/healthz")).StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaderIsIgnoredUnlessTrusted()
    {
        await using var untrusted = await ServerHarness.StartAsync(new ServerSettings { RateLimitPerMinute = 1 });
        HttpRequestMessage first = Post("/v1/render", Simple);
        first.Headers.Add("Fly-Client-IP", "1.1.1.1");
        HttpRequestMessage second = Post("/v1/render", Simple);
        second.Headers.Add("Fly-Client-IP", "2.2.2.2");
        Assert.Equal(HttpStatusCode.OK, (await untrusted.Client.SendAsync(first)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await untrusted.Client.SendAsync(second)).StatusCode);

        await using var trusted = await ServerHarness.StartAsync(new ServerSettings { RateLimitPerMinute = 1, TrustedProxyHeader = "Fly-Client-IP" });
        HttpRequestMessage third = Post("/v1/render", Simple);
        third.Headers.Add("Fly-Client-IP", "1.1.1.1");
        HttpRequestMessage fourth = Post("/v1/render", Simple);
        fourth.Headers.Add("Fly-Client-IP", "2.2.2.2");
        HttpRequestMessage fifth = Post("/v1/render", Simple);
        fifth.Headers.Add("Fly-Client-IP", "1.1.1.1");
        Assert.Equal(HttpStatusCode.OK, (await trusted.Client.SendAsync(third)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await trusted.Client.SendAsync(fourth)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await trusted.Client.SendAsync(fifth)).StatusCode);
    }

    [Fact]
    public async Task ForwardedHeaderWithGarbageFallsBackToTheConnection()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { RateLimitPerMinute = 1, TrustedProxyHeader = "Fly-Client-IP" });
        HttpRequestMessage first = Post("/v1/render", Simple);
        first.Headers.Add("Fly-Client-IP", "not-an-address-1");
        HttpRequestMessage second = Post("/v1/render", Simple);
        second.Headers.Add("Fly-Client-IP", "not-an-address-2");
        Assert.Equal(HttpStatusCode.OK, (await server.Client.SendAsync(first)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await server.Client.SendAsync(second)).StatusCode);
    }

    [Fact]
    public async Task Ipv6AddressesInTheSameSlash64ShareABucket()
    {
        await using var server = await ServerHarness.StartAsync(new ServerSettings { RateLimitPerMinute = 1, TrustedProxyHeader = "Fly-Client-IP" });
        HttpRequestMessage first = Post("/v1/render", Simple);
        first.Headers.Add("Fly-Client-IP", "2001:db8:1:2::1");
        HttpRequestMessage second = Post("/v1/render", Simple);
        second.Headers.Add("Fly-Client-IP", "2001:db8:1:2:ffff:ffff:ffff:ffff");
        HttpRequestMessage other = Post("/v1/render", Simple);
        other.Headers.Add("Fly-Client-IP", "2001:db8:1:3::1");
        Assert.Equal(HttpStatusCode.OK, (await server.Client.SendAsync(first)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await server.Client.SendAsync(second)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await server.Client.SendAsync(other)).StatusCode);
    }

    [Fact]
    public async Task ResponsesCarryStrictTransportSecurity()
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.GetAsync("/healthz");
        Assert.Equal("max-age=31536000; includeSubDomains", response.Headers.GetValues("Strict-Transport-Security").Single());
        HttpResponseMessage problem = await server.Client.SendAsync(Post("/v1/render?dpmm=9", Simple));
        Assert.True(problem.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task SlowBodiesDoNotBlockOtherRequestsAndTimeOut()
    {
        var settings = new ServerSettings { MaxConcurrency = 1, QueueLimit = 0, RateLimitPerMinute = 0, BodyTimeoutMilliseconds = 800 };
        await using var server = await ServerHarness.StartAsync(settings);
        var stalled = new Task<HttpResponseMessage>[3];
        for (int i = 0; i < stalled.Length; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/v1/render") { Content = new StallingContent(100_000) };
            stalled[i] = server.Client.SendAsync(request);
        }

        await Task.Delay(200);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        HttpResponseMessage healthy = await server.Client.SendAsync(Post("/v1/render", Simple));
        watch.Stop();
        Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        Assert.True(watch.ElapsedMilliseconds < 700, "healthy request took " + watch.ElapsedMilliseconds + " ms");

        foreach (Task<HttpResponseMessage> task in stalled)
        {
            HttpResponseMessage response = await task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(HttpStatusCode.RequestTimeout, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("/v1/render?dpmm=9")]
    [InlineData("/v1/render?dpmm=abc")]
    [InlineData("/v1/render?width=4in")]
    [InlineData("/v1/render?width=4in&height=6mm")]
    [InlineData("/v1/render?width=4in&height=6in&unit=furlong")]
    [InlineData("/v1/render?width=-4&height=6")]
    [InlineData("/v1/render?width=99999&height=99999")]
    [InlineData("/v1/render?width=1000in&height=1000in")]
    [InlineData("/v1/render?index=-1")]
    [InlineData("/v1/printers/9dpmm/labels/4x6/0/")]
    [InlineData("/v1/printers/8dpmm/labels/4by6/0/")]
    public async Task BadParametersAreRejected(string url)
    {
        await using var server = await ServerHarness.StartAsync();
        HttpResponseMessage response = await server.Client.SendAsync(Post(url, Simple));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UnitParameterAndSuffixesAreHonoured()
    {
        await using var server = await ServerHarness.StartAsync();
        byte[] inches = await (await server.Client.SendAsync(Post("/v1/render?width=2&height=1&unit=in", Simple))).Content.ReadAsByteArrayAsync();
        byte[] suffixed = await (await server.Client.SendAsync(Post("/v1/render?width=2in&height=1in", Simple))).Content.ReadAsByteArrayAsync();
        byte[] millimetres = await (await server.Client.SendAsync(Post("/v1/render?width=50.8mm&height=25.4mm", Simple))).Content.ReadAsByteArrayAsync();
        byte[] dots = await (await server.Client.SendAsync(Post("/v1/render?width=406&height=203", Simple))).Content.ReadAsByteArrayAsync();
        Assert.Equal(inches, suffixed);
        Assert.Equal(inches, millimetres);
        Assert.NotEmpty(dots);
    }

    [Fact]
    public async Task EmptyBodiesAndUnsupportedAcceptHeadersAreRejected()
    {
        await using var server = await ServerHarness.StartAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await server.Client.SendAsync(Post("/v1/render", "   "))).StatusCode);
        Assert.Equal(HttpStatusCode.NotAcceptable, (await server.Client.SendAsync(Post("/v1/render", Simple, "text/html"))).StatusCode);
    }

    [Fact]
    public async Task UnexpectedFailuresNeverLeakDetails()
    {
        await using var server = await ServerHarness.StartAsync(null, new ThrowingEngine());
        HttpResponseMessage response = await server.Client.SendAsync(Post("/v1/render", Simple));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret internal detail", body);
        Assert.DoesNotContain("   at ", body);
    }

    [Fact]
    public async Task CorsIsOffByDefaultAndConfigurable()
    {
        await using var closed = await ServerHarness.StartAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/v1/render") { Content = Body(Simple) };
        request.Headers.Add("Origin", "https://example.org");
        Assert.False((await closed.Client.SendAsync(request)).Headers.Contains("Access-Control-Allow-Origin"));

        await using var open = await ServerHarness.StartAsync(new ServerSettings { CorsOrigins = new[] { "https://example.org" } });
        var allowed = new HttpRequestMessage(HttpMethod.Post, "/v1/render") { Content = Body(Simple) };
        allowed.Headers.Add("Origin", "https://example.org");
        Assert.Equal("https://example.org", (await open.Client.SendAsync(allowed)).Headers.GetValues("Access-Control-Allow-Origin").Single());
        var denied = new HttpRequestMessage(HttpMethod.Post, "/v1/render") { Content = Body(Simple) };
        denied.Headers.Add("Origin", "https://evil.example");
        Assert.False((await open.Client.SendAsync(denied)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void SettingsReadTheEnvironmentWithSafeFallbacks()
    {
        var values = new System.Collections.Generic.Dictionary<string, string>
        {
            ["MAX_BODY_BYTES"] = "4096",
            ["TIMEOUT_MS"] = "abc",
            ["MAX_CONCURRENCY"] = "-5",
            ["CORS_ORIGINS"] = " https://a.example , ,https://b.example",
            ["TRUSTED_PROXY_HEADER"] = "Fly-Client-IP",
        };
        ServerSettings settings = ServerSettings.From(name => values.TryGetValue(name, out string? value) ? value : null);
        Assert.Equal(4096, settings.MaxBodyBytes);
        Assert.Equal(2000, settings.TimeoutMilliseconds);
        Assert.Equal(1, settings.MaxConcurrency);
        Assert.Equal(new[] { "https://a.example", "https://b.example" }, settings.CorsOrigins);
        Assert.Equal("Fly-Client-IP", settings.TrustedProxyHeader);
    }

    private sealed class StallingContent : HttpContent
    {
        private readonly long declaredLength;

        public StallingContent(long declaredLength)
        {
            this.declaredLength = declaredLength;
        }

        protected override async Task SerializeToStreamAsync(System.IO.Stream stream, System.Net.TransportContext? context)
        {
            await stream.WriteAsync(new byte[] { (byte)'^', (byte)'X' });
            await stream.FlushAsync();
            await Task.Delay(Timeout.Infinite);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = declaredLength;
            return true;
        }
    }

    private sealed class ThrowingEngine : IRenderEngine
    {
        public RenderResult Render(string zpl, RenderOptions options, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("secret internal detail");
        }
    }
}
