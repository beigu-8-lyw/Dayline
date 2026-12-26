using Dayline.Api.Common;
using Dayline.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public record AreaInput(string? Name, int SortOrder);
public record ProjectInput(string? Title, string? Goal, Guid? AreaId);
public record HeadingInput(string? Title, int SortOrder, bool Archived);
public record DeleteScope(Guid[]? AffectedIds, string? Action);

public sealed partial class TaskService
{
    private IQueryable<PersonalProject> Projects(Guid owner) => db.PersonalProjects.Where(p => p.OwnerId == owner);
    private static IResult ReadOnlyProject() => ApiErrors.Conflict("已完成或归档的项目仅支持查阅");
    private Task<bool> Locked(TaskItem task) => task.ProjectId == null ? Task.FromResult(false)
        : Projects(task.OwnerId).AnyAsync(p => p.Id == task.ProjectId && p.Status != "ACTIVE");

    public async Task<IResult> Workspace(Guid owner)
    {
        var areas = await db.Areas.Where(a => a.OwnerId == owner).OrderBy(a => a.SortOrder)
            .ThenBy(a => a.Name).ThenBy(a => a.Id).ToListAsync();
        var projects = await Projects(owner).OrderByDescending(p => p.ClosedAt).ThenBy(p => p.Title)
            .Select(p => new { p.Id, p.Title, p.AreaId, p.Status, p.ClosedAt }).ToListAsync();
        return Results.Ok(new { areas, projects });
    }

    public async Task<IResult> ProjectDetail(Guid owner, Guid id)
    {
        var p = await Projects(owner).SingleOrDefaultAsync(p => p.Id == id);
        if (p == null) return ApiErrors.NotFound();
        var headings = await db.ProjectHeadings.Where(h => h.ProjectId == id)
            .OrderBy(h => h.SortOrder).ThenBy(h => h.Title).ThenBy(h => h.Id).ToListAsync();
        var tasks = await db.Tasks.Where(t => t.OwnerId == owner && t.ProjectId == id)
            .OrderBy(t => t.CreatedAt).Select(t => new { t.Id, t.Title, t.HeadingId, t.CompletedAt }).ToListAsync();
        var completed = tasks.Count(t => t.CompletedAt != null);
        return Reply(p, new { project = p, headings, tasks, total = tasks.Count, completed,
            progress = tasks.Count == 0 ? (double?)null : (double)completed / tasks.Count });
    }

    public async Task<IResult> SaveArea(Guid owner, Guid? id, AreaInput input, string? version)
    {
        var a = id == null ? new Area { OwnerId = owner }
            : await db.Areas.SingleOrDefaultAsync(a => a.Id == id && a.OwnerId == owner);
        if (a == null) return ApiErrors.NotFound();
        if (id != null && !ETags.Matches(version, a.Version)) return ApiErrors.PreconditionFailed();
        if (input.Name?.Trim() is not { Length: > 0 and <= 200 } name || input.SortOrder < 0)
            return ApiErrors.Validation("领域名称须为 1–200 字符，序号不能为负");
        a.Name = name;
        a.SortOrder = input.SortOrder;
        if (id == null) db.Areas.Add(a);
        await db.SaveChangesAsync();
        return Reply(a, a, id == null ? 201 : 200);
    }

    public async Task<IResult> DeleteArea(Guid owner, Guid id, DeleteScope scope, string? version)
    {
        var a = await db.Areas.SingleOrDefaultAsync(a => a.Id == id && a.OwnerId == owner);
        if (a == null) return ApiErrors.NotFound();
        if (!ETags.Matches(version, a.Version)) return ApiErrors.PreconditionFailed();
        var projects = await Projects(owner).Where(p => p.AreaId == id).ToListAsync();
        if (scope.Action != "keep" || scope.AffectedIds == null ||
            !scope.AffectedIds.ToHashSet().SetEquals(projects.Select(p => p.Id)))
            return ApiErrors.Conflict("请刷新并确认受影响的项目，删除领域将保留全部项目");
        foreach (var p in projects) p.AreaId = null;
        db.Areas.Remove(a);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    public async Task<IResult> SaveProject(Guid owner, Guid? id, ProjectInput input, string? version)
    {
        var p = id == null ? new PersonalProject { OwnerId = owner }
            : await Projects(owner).SingleOrDefaultAsync(p => p.Id == id);
        if (p == null) return ApiErrors.NotFound();
        if (p.Status != "ACTIVE") return ReadOnlyProject();
        if (id != null && !ETags.Matches(version, p.Version)) return ApiErrors.PreconditionFailed();
        if (input.Title?.Trim() is not { Length: > 0 and <= 200 } title || input.Goal?.Length > 2000)
            return ApiErrors.Validation("项目名称须为 1–200 字符，目标最多 2000 字符");
        if (input.AreaId != null && !await db.Areas.AnyAsync(a => a.OwnerId == owner && a.Id == input.AreaId))
            return ApiErrors.Validation("领域不可用");
        p.Title = title;
        p.Goal = input.Goal?.Trim();
        p.AreaId = input.AreaId;
        if (id == null) db.PersonalProjects.Add(p);
        await db.SaveChangesAsync();
        return Reply(p, p, id == null ? 201 : 200);
    }

    public async Task<IResult> CloseProject(Guid owner, Guid id, string status, string? version)
    {
        var p = await Projects(owner).SingleOrDefaultAsync(p => p.Id == id);
        if (p == null) return ApiErrors.NotFound();
        if (!ETags.Matches(version, p.Version)) return ApiErrors.PreconditionFailed();
        if (p.Status != "ACTIVE") return ReadOnlyProject();
        if (status is not ("COMPLETED" or "ARCHIVED")) return ApiErrors.Validation("请选择完成或归档");
        p.Status = status;
        p.ClosedAt = Now;
        await StopRules(owner, db.Tasks.Where(t => t.OwnerId == owner && t.ProjectId == id));
        await db.SaveChangesAsync();
        return Reply(p, p);
    }

    private async Task StopRules(Guid owner, IQueryable<TaskItem> sources)
    {
        var rules = await db.Rules.Where(r => r.OwnerId == owner && r.Active &&
            sources.Any(t => t.Id == r.SourceTaskId)).ToListAsync();
        foreach (var rule in rules) rule.Active = false;
    }

    public async Task<IResult> SaveHeading(Guid owner, Guid projectId, Guid? id, HeadingInput input, string? version)
    {
        var p = await Projects(owner).SingleOrDefaultAsync(p => p.Id == projectId);
        if (p == null) return ApiErrors.NotFound();
        if (p.Status != "ACTIVE") return ReadOnlyProject();
        var h = id == null ? new ProjectHeading { ProjectId = projectId }
            : await db.ProjectHeadings.SingleOrDefaultAsync(h => h.ProjectId == projectId && h.Id == id);
        if (h == null) return ApiErrors.NotFound();
        if (id != null && !ETags.Matches(version, h.Version)) return ApiErrors.PreconditionFailed();
        if (input.Title?.Trim() is not { Length: > 0 and <= 200 } title || input.SortOrder < 0)
            return ApiErrors.Validation("分组标题须为 1–200 字符，序号不能为负");
        h.Title = title;
        h.SortOrder = input.SortOrder;
        h.Archived = input.Archived;
        if (id == null) db.ProjectHeadings.Add(h);
        await db.SaveChangesAsync();
        return Reply(h, h, id == null ? 201 : 200);
    }

    public async Task<IResult> DeleteHeading(Guid owner, Guid projectId, Guid id, DeleteScope scope, string? version)
    {
        var p = await Projects(owner).SingleOrDefaultAsync(p => p.Id == projectId);
        if (p == null) return ApiErrors.NotFound();
        if (p.Status != "ACTIVE") return ReadOnlyProject();
        var h = await db.ProjectHeadings.SingleOrDefaultAsync(h => h.ProjectId == projectId && h.Id == id);
        if (h == null) return ApiErrors.NotFound();
        if (!ETags.Matches(version, h.Version)) return ApiErrors.PreconditionFailed();
        // Soft-deleted rows still reference the heading through the composite foreign key.
        var query = db.Tasks.IgnoreQueryFilters().Where(t => t.OwnerId == owner && t.ProjectId == projectId && t.HeadingId == id);
        var tasks = await query.ToListAsync();
        if (scope.Action is not ("keep" or "delete") || scope.AffectedIds == null ||
            !scope.AffectedIds.ToHashSet().SetEquals(tasks.Where(t => t.DeletedAt == null).Select(t => t.Id)))
            return ApiErrors.Conflict("请刷新并确认分组内的任务及其处理方式");
        if (scope.Action == "delete") await StopRules(owner, query);
        var now = Now;
        foreach (var t in tasks)
        {
            t.HeadingId = null;
            if (t.DeletedAt != null) continue;
            t.UpdatedAt = now;
            if (scope.Action == "delete") t.DeletedAt = now;
        }
        db.ProjectHeadings.Remove(h);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
