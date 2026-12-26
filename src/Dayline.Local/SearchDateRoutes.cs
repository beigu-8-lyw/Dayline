using System.Text.Json;
using Dayline.Api.Common;
using Dayline.Api.Services;

namespace Dayline.Api;

/// <summary>UC27 全局搜索与 UC28 自然语言日期解析路由（设计 §7.3–7.4）。</summary>
public static class SearchDateRoutes
{
    public static void MapSearchAndDates(this WebApplication app)
    {
        app.MapGet("/api/v1/search", async (HttpContext http, SearchService svc, string? q, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.SearchAsync(actor, q, ct);
        });

        app.MapPost("/api/v1/dates/parse", (HttpContext http, DateParseService svc, JsonElement body) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : svc.Parse(body, actor);
        });
    }
}
