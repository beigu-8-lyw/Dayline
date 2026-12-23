using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;

namespace Dayline.Api;

public static class SharedRoutes
{
    public static void MapSharedSchedules(this WebApplication app)
    {
        app.MapGet("/api/v1/shared-projects/{p:guid}/schedules", async (HttpContext http, SharedScheduleService svc,
            Guid p, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.ListAsync(actor, p, ct);
        });

        app.MapPost("/api/v1/shared-projects/{p:guid}/schedules", async (HttpContext http, SharedScheduleService svc,
            Guid p, PublishSharedScheduleRequest req, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            if (actor is null) return ApiErrors.Unauthenticated();
            return await svc.PublishAsync(actor, p, req, http.Request.Headers["Idempotency-Key"].FirstOrDefault(), ct);
        });

        app.MapGet("/api/v1/shared-schedules/{id:guid}", async (HttpContext http, SharedScheduleService svc,
            Guid id, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.GetAsync(actor, id, ct);
        });

        app.MapPatch("/api/v1/shared-schedules/{id:guid}", async (HttpContext http, SharedScheduleService svc,
            Guid id, PatchSharedScheduleRequest req, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            if (actor is null) return ApiErrors.Unauthenticated();
            return await svc.PatchAsync(actor, id, req, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
        });

        app.MapPut("/api/v1/shared-schedules/{id:guid}/completion", async (HttpContext http, SharedScheduleService svc,
            Guid id, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            if (actor is null) return ApiErrors.Unauthenticated();
            return await svc.CompleteAsync(actor, id, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
        });

        app.MapPut("/api/v1/shared-schedules/{id:guid}/cancellation", async (HttpContext http, SharedScheduleService svc,
            Guid id, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            if (actor is null) return ApiErrors.Unauthenticated();
            return await svc.CancelAsync(actor, id, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
        });
    }
}
