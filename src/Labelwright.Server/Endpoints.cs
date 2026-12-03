using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Labelwright;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace Server;

internal static class Endpoints
{
    private const double MillimetresPerInch = 25.4;

    private const string PrefetchedBodyKey = "labelwright.body";

    public static void Map(WebApplication app, ServerSettings settings)
    {
        app.MapGet("/healthz", () => Results.Text("ok", "text/plain"));
        app.MapGet("/", () => Results.Json(BuildInfo(settings), ApiJson.Default.InfoDto));

        app.MapPost("/v1/render", (HttpContext context, IRenderEngine engine) => HandleRender(context, engine, settings));

        string labelary = "/v1/printers/{dpmm}/labels/{size}/{index}";
        app.MapPost(labelary, (HttpContext context, IRenderEngine engine) => HandleLabelaryPost(context, engine, settings));
        app.MapGet(labelary + "/{**zpl}", (HttpContext context, IRenderEngine engine) => HandleLabelaryGet(context, engine, settings));
    }

    private static InfoDto BuildInfo(ServerSettings settings)
    {
        return new InfoDto
        {
            Name = ProductInfo.Name,
            Version = ProductInfo.Version,
            Limits = new LimitsDto
            {
                MaxBodyBytes = settings.MaxBodyBytes,
                TimeoutMilliseconds = settings.TimeoutMilliseconds,
                MaxConcurrency = settings.MaxConcurrency,
                RateLimitPerMinute = settings.RateLimitPerMinute,
                MaxLabels = settings.MaxLabels,
                MaxWidthDots = settings.MaxWidthDots,
                MaxHeightDots = settings.MaxHeightDots,
            },
        };
    }

    private static async Task<IResult> HandleRender(HttpContext context, IRenderEngine engine, ServerSettings settings)
    {
        IQueryCollection query = context.Request.Query;
        if (!RenderParameterParser.TryParse(query["dpmm"], query["width"], query["height"], query["unit"], query["index"], settings.MaxLabels - 1, out RenderParameters parameters, out string error))
        {
            return Problem(StatusCodes.Status400BadRequest, "Invalid parameters", error);
        }

        return await RenderBody(context, engine, settings, parameters);
    }

    private static async Task<IResult> HandleLabelaryPost(HttpContext context, IRenderEngine engine, ServerSettings settings)
    {
        if (!TryLabelaryParameters(context, settings, out RenderParameters parameters, out IResult? failure))
        {
            return failure!;
        }

        return await RenderBody(context, engine, settings, parameters);
    }

    private static Task<IResult> HandleLabelaryGet(HttpContext context, IRenderEngine engine, ServerSettings settings)
    {
        if (!TryLabelaryParameters(context, settings, out RenderParameters parameters, out IResult? failure))
        {
            return Task.FromResult(failure!);
        }

        string zpl = context.Request.RouteValues["zpl"] as string ?? string.Empty;
        if (zpl.Length == 0)
        {
            return Task.FromResult(Problem(StatusCodes.Status400BadRequest, "ZPL required", "The ZPL must be given in the path."));
        }

        return Task.FromResult(RenderText(context, engine, settings, parameters, zpl));
    }

    private static bool TryLabelaryParameters(HttpContext context, ServerSettings settings, out RenderParameters parameters, out IResult? failure)
    {
        failure = null;
        RouteValueDictionary route = context.Request.RouteValues;
        string size = route["size"] as string ?? string.Empty;
        if (!RenderParameterParser.TryParseLabelarySize(size, out double width, out double height))
        {
            parameters = new RenderParameters();
            failure = Problem(StatusCodes.Status400BadRequest, "Invalid parameters", "The label size must look like 4x6 (inches).");
            return false;
        }

        string widthText = width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "in";
        string heightText = height.ToString(System.Globalization.CultureInfo.InvariantCulture) + "in";
        if (!RenderParameterParser.TryParse(route["dpmm"] as string, widthText, heightText, null, route["index"] as string, settings.MaxLabels - 1, out parameters, out string error))
        {
            failure = Problem(StatusCodes.Status400BadRequest, "Invalid parameters", error);
            return false;
        }

        return true;
    }

    private static Task<IResult> RenderBody(HttpContext context, IRenderEngine engine, ServerSettings settings, RenderParameters parameters)
    {
        if (!context.Items.TryGetValue(PrefetchedBodyKey, out object? stored) || stored is not string zpl)
        {
            return Task.FromResult(Problem(StatusCodes.Status400BadRequest, "Bad request", "The request body could not be read."));
        }

        if (zpl.Trim().Length == 0)
        {
            return Task.FromResult(Problem(StatusCodes.Status400BadRequest, "ZPL required", "The request body is empty."));
        }

        return Task.FromResult(RenderText(context, engine, settings, parameters, zpl));
    }

    public static async Task PrefetchBody(HttpContext context, ServerSettings settings, RequestDelegate next)
    {
        if (!HttpMethods.IsPost(context.Request.Method) || !context.Request.Path.StartsWithSegments("/v1"))
        {
            await next(context);
            return;
        }

        IResult? failure = null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        deadline.CancelAfter(settings.BodyTimeoutMilliseconds);
        try
        {
            string? text = await ReadBody(context, settings.MaxBodyBytes, deadline.Token);
            if (text == null)
            {
                failure = Problem(StatusCodes.Status413PayloadTooLarge, "Request body too large", "The ZPL body exceeds " + settings.MaxBodyBytes + " bytes.");
            }
            else
            {
                context.Items[PrefetchedBodyKey] = text;
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException)
        {
            failure = Problem(StatusCodes.Status408RequestTimeout, "Request body timed out", "The request body was not received within " + settings.BodyTimeoutMilliseconds + " ms.");
        }
        catch (BadHttpRequestException exception)
        {
            failure = Problem(exception.StatusCode, "Bad request", "The request body could not be read.");
        }
        catch (IOException)
        {
            failure = Problem(StatusCodes.Status400BadRequest, "Bad request", "The request body could not be read.");
        }

        if (failure != null)
        {
            await failure.ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static IResult RenderText(HttpContext context, IRenderEngine engine, ServerSettings settings, RenderParameters parameters, string zpl)
    {
        if (!Negotiate(context.Request.Headers.Accept, out bool json))
        {
            return Problem(StatusCodes.Status406NotAcceptable, "Not acceptable", "Supported responses are image/png and application/json.");
        }

        if (parameters.HasSize && ExceedsSize(settings, parameters))
        {
            return Problem(StatusCodes.Status400BadRequest, "Invalid parameters", "The label size exceeds the configured limits.");
        }

        RenderOptions options = RenderOptionsFactory.Create(settings, parameters);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(settings.TimeoutMilliseconds);

        RenderResult result;
        try
        {
            result = engine.Render(zpl, options, timeout.Token);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return Results.StatusCode(499);
        }
        catch (OperationCanceledException)
        {
            return Problem(StatusCodes.Status408RequestTimeout, "Render timed out", "Rendering took longer than " + settings.TimeoutMilliseconds + " ms.");
        }
        catch (ZplLimitException exception)
        {
            return Problem(StatusCodes.Status422UnprocessableEntity, "Render limit exceeded", exception.LimitName + " limit exceeded.");
        }

        if (json)
        {
            return Results.Json(ToResponse(result), ApiJson.Default.RenderResponse);
        }

        if (parameters.Index >= result.Labels.Count)
        {
            return Problem(StatusCodes.Status404NotFound, "Label not found", "The ZPL produced " + result.Labels.Count + " label(s).");
        }

        context.Response.Headers["X-Total-Count"] = result.Labels.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.Response.Headers["X-Warnings-Count"] = result.Warnings.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Results.Bytes(result.Labels[parameters.Index].ToPng(), "image/png");
    }

    private static bool ExceedsSize(ServerSettings settings, RenderParameters parameters)
    {
        double factor = parameters.Unit switch
        {
            LabelUnit.Inches => MillimetresPerInch * parameters.Dpmm,
            LabelUnit.Millimetres => parameters.Dpmm,
            _ => 1.0,
        };
        double width = parameters.Width * factor;
        double height = parameters.Height * factor;
        return width > settings.MaxWidthDots || height > settings.MaxHeightDots || width * height > settings.MaxTotalPixels;
    }

    private static RenderResponse ToResponse(RenderResult result)
    {
        var response = new RenderResponse();
        for (int i = 0; i < result.Labels.Count; i++)
        {
            LabelImage label = result.Labels[i];
            response.Labels.Add(new LabelDto { Index = i, Width = label.Width, Height = label.Height, Png = Convert.ToBase64String(label.ToPng()) });
        }

        foreach (RenderWarning warning in result.Warnings)
        {
            response.Warnings.Add(new WarningDto { Kind = warning.Kind.ToString(), Command = warning.Command, Position = warning.Position, Message = warning.Message });
        }

        return response;
    }

    private static bool Negotiate(StringValues accept, out bool json)
    {
        json = false;
        if (StringValues.IsNullOrEmpty(accept))
        {
            return true;
        }

        bool png = false;
        foreach (string? header in accept)
        {
            if (header == null)
            {
                continue;
            }

            foreach (string part in header.Split(','))
            {
                string type = part.Split(';')[0].Trim();
                if (type.Equals("application/json", StringComparison.OrdinalIgnoreCase))
                {
                    json = true;
                }
                else if (type.Equals("image/png", StringComparison.OrdinalIgnoreCase) || type == "*/*" || type.Equals("image/*", StringComparison.OrdinalIgnoreCase))
                {
                    png = true;
                }
            }
        }

        if (json && png)
        {
            json = false;
        }

        return json || png;
    }

    private static async Task<string?> ReadBody(HttpContext context, int maxBytes, CancellationToken cancellationToken)
    {
        long? declared = context.Request.ContentLength;
        if (declared > maxBytes)
        {
            return null;
        }

        var buffer = new byte[(int)Math.Clamp(declared ?? 4096, 1, maxBytes)];
        int length = 0;
        while (true)
        {
            if (length == buffer.Length)
            {
                if (length >= maxBytes)
                {
                    int probe = await context.Request.Body.ReadAsync(new byte[1], cancellationToken);
                    if (probe > 0)
                    {
                        return null;
                    }

                    break;
                }

                Array.Resize(ref buffer, (int)Math.Min((long)buffer.Length * 2, maxBytes));
            }

            int read = await context.Request.Body.ReadAsync(buffer.AsMemory(length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            length += read;
        }

        return System.Text.Encoding.UTF8.GetString(buffer, 0, length);
    }

    public static IResult Problem(int status, string title, string? detail)
    {
        return Results.Json(new ProblemDto { Title = title, Status = status, Detail = detail }, ApiJson.Default.ProblemDto, "application/problem+json", status);
    }
}

internal static class ProductInfo
{
    public static string Name { get; } = ReadName();

    public static string Version { get; } = ReadVersion();

    private static string ReadName()
    {
        foreach (AssemblyMetadataAttribute attribute in typeof(ProductInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (attribute.Key == "ProductName" && !string.IsNullOrEmpty(attribute.Value))
            {
                return attribute.Value;
            }
        }

        return "service";
    }

    private static string ReadVersion()
    {
        string? version = typeof(ProductInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(version))
        {
            return "0.0.0";
        }

        int plus = version.IndexOf('+');
        return plus > 0 ? version.Substring(0, plus) : version;
    }
}
