namespace Dayline.Api.Services;

/// <summary>在 JSON 响应上附加 ETag 响应头的包装。</summary>
public sealed class ETagResult : IResult
{
    private readonly IResult _inner;
    private readonly string _etag;
    public ETagResult(IResult inner, string etag) { _inner = inner; _etag = etag; }

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.Headers.ETag = _etag;
        await _inner.ExecuteAsync(httpContext);
    }
}
