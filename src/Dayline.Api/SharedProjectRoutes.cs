using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;

namespace Dayline.Api;

/// <summary>共享项目与成员邀请路由（UC31–UC33；设计 §8.2）。</summary>
public static class SharedProjectRoutes
{
    public static void MapSharedProjects(this WebApplication app)
    {
        app.MapGet("/api/v1/shared-projects", async (HttpContext http, SharedProjectService svc, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.ListAsync(actor, ct);
        });

        app.MapPost("/api/v1/shared-projects", async (HttpContext http, SharedProjectService svc,
            CreateSharedProjectRequest req, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            if (actor is null) return ApiErrors.Unauthenticated();
            return await svc.CreateAsync(actor, req, http.Request.Headers["Idempotency-Key"].FirstOrDefault(), ct);
        });

        app.MapGet("/api/v1/shared-projects/{p:guid}/members", async (HttpContext http, SharedProjectService svc,
            Guid p, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.MembersAsync(actor, p, ct);
        });

        app.MapPost("/api/v1/shared-projects/{p:guid}/invitations", async (HttpContext http, SharedProjectService svc,
            Guid p, InviteMemberRequest req, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.InviteAsync(actor, p, req, ct);
        });

        app.MapGet("/api/v1/me/invitations", async (HttpContext http, SharedProjectService svc, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.MyInvitationsAsync(actor, ct);
        });

        app.MapPut("/api/v1/invitations/{id:guid}/decline", async (HttpContext http, SharedProjectService svc,
            Guid id, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.DeclineAsync(actor, id, ct);
        });

        app.MapPut("/api/v1/invitations/{id:guid}/acceptance", async (HttpContext http, SharedProjectService svc,
            Guid id, CancellationToken ct) =>
        {
            var actor = http.GetActor();
            return actor is null ? ApiErrors.Unauthenticated() : await svc.AcceptAsync(actor, id, ct);
        });
    }
}
