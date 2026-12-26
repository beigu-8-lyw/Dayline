using System.Text.Json;
using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api;

public static class TaskRoutes
{
    private static Guid Owner(HttpContext h) => h.GetActor()!.UserId;
    private static string? Version(HttpContext h) => h.Request.Headers.IfMatch.FirstOrDefault();

    public static void MapTasks(this WebApplication app)
    {
        var g = app.MapGroup("/api/v1");
        g.AddEndpointFilter(async (context, next) =>
        {
            var h = context.HttpContext;
            if (h.GetActor() == null) return ApiErrors.Unauthenticated();
            if (HttpMethods.IsGet(h.Request.Method)) return await next(context);
            var db = h.RequestServices.GetRequiredService<DaylineDbContext>();
            return await Write(db, Owner(h), () => next(context).AsTask(), h.RequestAborted);
        });
        g.MapGet("/projects", (HttpContext h, TaskService s)
            => s.Workspace(Owner(h)));
        g.MapGet("/projects/{id:guid}", (HttpContext h, TaskService s, Guid id)
            => s.ProjectDetail(Owner(h), id));
        g.MapPost("/areas", (HttpContext h, TaskService s, AreaInput body)
            => s.SaveArea(Owner(h), null, body, null));
        g.MapPut("/areas/{id:guid}", (HttpContext h, TaskService s, Guid id, AreaInput body)
            => s.SaveArea(Owner(h), id, body, Version(h)));
        g.MapPost("/areas/{id:guid}/delete", (HttpContext h, TaskService s, Guid id, DeleteScope body)
            => s.DeleteArea(Owner(h), id, body, Version(h)));
        g.MapPost("/projects", (HttpContext h, TaskService s, ProjectInput body)
            => s.SaveProject(Owner(h), null, body, null));
        g.MapPut("/projects/{id:guid}", (HttpContext h, TaskService s, Guid id, ProjectInput body)
            => s.SaveProject(Owner(h), id, body, Version(h)));
        g.MapPost("/projects/{id:guid}/complete", (HttpContext h, TaskService s, Guid id)
            => s.CloseProject(Owner(h), id, "COMPLETED", Version(h)));
        g.MapPost("/projects/{id:guid}/archive", (HttpContext h, TaskService s, Guid id)
            => s.CloseProject(Owner(h), id, "ARCHIVED", Version(h)));
        g.MapPost("/projects/{projectId:guid}/headings", (HttpContext h, TaskService s, Guid projectId, HeadingInput body)
            => s.SaveHeading(Owner(h), projectId, null, body, null));
        g.MapPut("/projects/{projectId:guid}/headings/{id:guid}", (HttpContext h, TaskService s, Guid projectId, Guid id, HeadingInput body)
            => s.SaveHeading(Owner(h), projectId, id, body, Version(h)));
        g.MapPost("/projects/{projectId:guid}/headings/{id:guid}/delete", (HttpContext h, TaskService s, Guid projectId, Guid id, DeleteScope body)
            => s.DeleteHeading(Owner(h), projectId, id, body, Version(h)));
        g.MapGet("/tasks", (HttpContext h, TaskService s, Guid? projectId, Guid? headingId, Guid? tagId, bool? inbox)
            => s.List(Owner(h), projectId, headingId, tagId, inbox));
        g.MapGet("/projects/{id:guid}/progress", (HttpContext h, TaskService s, Guid id) => s.Progress(Owner(h), id));
        g.MapGet("/tasks/targets", (HttpContext h, TaskService s) => s.Targets(Owner(h)));
        g.MapGet("/tasks/{id:guid}", (HttpContext h, TaskService s, Guid id) => s.Get(Owner(h), id));
        g.MapGet("/tasks/{id:guid}/recurrence", (HttpContext h, TaskService s, Guid id)
            => s.Recurrence(h.GetActor()!, id, null, null));
        g.MapPut("/tasks/{id:guid}/recurrence", (HttpContext h, TaskService s, Guid id, RuleInput body)
            => s.Recurrence(h.GetActor()!, id, body, Version(h)));
        g.MapPost("/tasks", (HttpContext h, TaskService s, JsonElement body) => s.Save(Owner(h), null, body, null));
        g.MapPatch("/tasks/{id:guid}", (HttpContext h, TaskService s, Guid id, JsonElement body)
            => s.Save(Owner(h), id, body, Version(h)));
        g.MapDelete("/tasks/{id:guid}", (HttpContext h, TaskService s, Guid id) => s.Delete(Owner(h), id, Version(h)));
        g.MapPut("/tasks/{id:guid}/completion", (HttpContext h, TaskService s, Guid id, CompletionRequest body)
            => s.Complete(Owner(h), id, body));
        g.MapPut("/tasks/{id:guid}/checklist", (HttpContext h, TaskService s, Guid id, ChecklistInput body)
            => s.Checklist(Owner(h), id, body, Version(h)));
        g.MapPut("/tasks/{id:guid}/tags", (HttpContext h, TaskService s, Guid id, TagSelection body)
            => s.Save(Owner(h), id, JsonSerializer.SerializeToElement(body), Version(h)));
        g.MapGet("/tags", (HttpContext h, TaskService s) => s.Tags(Owner(h)));
        g.MapPost("/tags", (HttpContext h, TaskService s, TagInput body) => s.ChangeTag(Owner(h), null, body, null));
        g.MapPatch("/tags/{id:guid}", (HttpContext h, TaskService s, Guid id, TagInput body)
            => s.ChangeTag(Owner(h), id, body, Version(h)));
        g.MapDelete("/tags/{id:guid}", (HttpContext h, TaskService s, Guid id) => s.ChangeTag(Owner(h), id, null, Version(h)));
        g.MapGet("/projects/{id:guid}/tags", (HttpContext h, TaskService s, Guid id)
            => s.ProjectTags(Owner(h), id, null, null));
        g.MapPut("/projects/{id:guid}/tags", (HttpContext h, TaskService s, Guid id, TagSelection body)
            => s.ProjectTags(Owner(h), id, body, Version(h)));
    }

    // All task writers (including the recurrence worker) take the same transaction-owned lock.
    public static async Task<object?> Write(DaylineDbContext db, Guid owner, Func<Task<object?>> action, CancellationToken ct)
    {
        if (db.Database.IsSqlite())
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await action();
            await transaction.CommitAsync(ct);
            return result;
        }
        if (!db.Database.IsSqlServer()) return await action();
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                var resource = "Dayline.Tasks." + owner;
                await db.Database.ExecuteSqlInterpolatedAsync($@"
                    DECLARE @rc int;
                    EXEC @rc = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive',
                        @LockOwner='Transaction', @LockTimeout=5000;
                    IF @rc < 0 THROW 51000, 'Task lock timeout', 1;", ct);
                var result = await action();
                await tx.CommitAsync(ct);
                return result;
            }
            catch (Exception e) when (e.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 or 51000 })
            {
                if (attempt >= 2) return ApiErrors.Conflict("写入冲突，请刷新后重试");
                db.ChangeTracker.Clear();
                await Task.Delay(50 * (attempt + 1), ct);
            }
        }
    }
}
