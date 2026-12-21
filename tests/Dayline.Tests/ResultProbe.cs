using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Dayline.Tests;

/// <summary>执行 IResult 并读取状态码与 JSON 响应体。</summary>
public static class ResultProbe
{
    private static readonly ServiceProvider Services = BuildServices();

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions();
        return services.BuildServiceProvider();
    }

    public sealed record Probe(int Status, string Body)
    {
        public JsonElement Json => JsonDocument.Parse(Body).RootElement;
        public string? ETag { get; init; }
    }

    public static async Task<Probe> ExecuteAsync(IResult result)
    {
        var ctx = new DefaultHttpContext { RequestServices = Services };
        ctx.Response.Body = new MemoryStream();
        await result.ExecuteAsync(ctx);
        ctx.Response.Body.Position = 0;
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        var etag = ctx.Response.Headers.ETag.FirstOrDefault();
        return new Probe(ctx.Response.StatusCode, body) { ETag = etag };
    }

    public static async Task<(int Status, string Body, string? ETag)> ExecuteAsync(IResult result, bool withEtag)
    {
        var ctx = new DefaultHttpContext { RequestServices = Services };
        ctx.Response.Body = new MemoryStream();
        await result.ExecuteAsync(ctx);
        ctx.Response.Body.Position = 0;
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        return (ctx.Response.StatusCode, body, ctx.Response.Headers.ETag.FirstOrDefault());
    }
}

/// <summary>可控制当前时间的 TimeProvider。</summary>
public sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now;
    public FakeClock(DateTimeOffset now) => _now = now;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
    public void Set(DateTimeOffset now) => _now = now;
}
