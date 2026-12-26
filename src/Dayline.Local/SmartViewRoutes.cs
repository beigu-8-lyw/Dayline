using Dayline.Api.Common;
using Dayline.Api.Services;

namespace Dayline.Api;

/// <summary>智能视图路由（设计 §7.2；UC25、UC26、UC30）：GET /api/v1/views/{view}。</summary>
public static class SmartViewRoutes
{
    public static void MapSmartViews(this WebApplication app)
    {
        app.MapGet("/api/v1/views/{view}", async (HttpContext http, SmartViewService svc,
            string view, string? timeZone, int? days, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated()
                : await svc.GetAsync(actor, view, timeZone, days, ct);
        });
    }
}
