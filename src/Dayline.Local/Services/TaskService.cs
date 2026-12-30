using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

// Missing properties preserve existing values. Explicit null clears an optional field.
public sealed class TaskEdit
{
    public string? Title { get; init; }
    public string? Note { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? HeadingId { get; init; }
    public DateOnly? PlannedDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? StartTime { get; init; }
    public string? DueTime { get; init; }
    public bool IsAllDay { get; init; }
    public Guid? CategoryId { get; init; }
    public CheckInput[]? Checklist { get; init; }
    public bool IsSomeday { get; init; }
    public Guid[]? TagIds { get; init; }
}

public record TagInput(string? Name);
public record TagSelection(Guid[]? TagIds);
public record CheckInput(Guid? Id, string? Content, bool IsChecked);
public record ChecklistInput(CheckInput[]? Items);

public sealed partial class TaskService(DaylineDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IResult> Targets(Guid owner)
    {
        var projects = db.PersonalProjects.Where(p => p.OwnerId == owner && p.Status == "ACTIVE");
        return Results.Ok(new
        {
            projects = await projects.OrderBy(p => p.Title).Select(p => new { p.Id, p.Title, p.AreaId }).ToListAsync(),
            headings = await db.ProjectHeadings.Where(h => !h.Archived && projects.Any(p => p.Id == h.ProjectId))
                .OrderBy(h => h.SortOrder).ThenBy(h => h.Title).ToListAsync()
        });
    }
    private IQueryable<TaskItem> Owned(Guid owner) => db.Tasks.Where(t => t.OwnerId == owner)
        .Include(t => t.Tags).Include(t => t.Checklist).AsSplitQuery();

    private static object Detail(TaskItem t) => new
    {
        t.Id, t.Title, t.Note, t.ProjectId, t.HeadingId, t.PlannedDate, t.DueDate, t.IsSomeday, t.StartTime, t.DueTime, t.IsAllDay, t.CategoryId,
        t.CompletedAt, t.Version, t.CreatedAt, t.UpdatedAt, t.RuleId, t.CycleDate,
        hasRecurrence = t.RuleId != null, hasNote = !string.IsNullOrWhiteSpace(t.Note),
        checklistTotal = t.Checklist.Count, checklistChecked = t.Checklist.Count(c => c.IsChecked),
        checklist = t.Checklist.OrderBy(c => c.SortOrder), tags = t.Tags.Select(x => x.TagId)
    };

    private static IResult Reply(IVersioned row, object data, int status = 200) =>
        new ETagResult(Results.Json(data, statusCode: status), ETags.Format(row.Version));

    public async Task<IResult> List(Guid owner, Guid? projectId, Guid? headingId, Guid? tagId, bool? inbox)
    {
        var q = Owned(owner).AsNoTracking();
        if (projectId != null) q = q.Where(t => t.ProjectId == projectId);
        else q = q.Where(t => t.ProjectId == null || db.PersonalProjects.Any(p =>
            p.OwnerId == owner && p.Id == t.ProjectId && p.Status == "ACTIVE"));
        if (headingId != null) q = q.Where(t => t.HeadingId == headingId);
        if (tagId != null) q = q.Where(t => t.Tags.Any(x => x.TagId == tagId));
        if (inbox == true) q = q.Where(t => t.ProjectId == null && !t.IsSomeday && t.CompletedAt == null);
        var items = await q.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync();
        return Results.Ok(new { items = items.Select(Detail) });
    }

    public async Task<IResult> Get(Guid owner, Guid id)
    {
        var t = await Owned(owner).SingleOrDefaultAsync(x => x.Id == id);
        return t == null ? ApiErrors.NotFound() : Reply(t, Detail(t));
    }

    public async Task<IResult> Progress(Guid owner, Guid id)
    {
        if (!await db.PersonalProjects.AnyAsync(x => x.Id == id && x.OwnerId == owner))
            return ApiErrors.NotFound();
        var counts = await db.Tasks.Where(t => t.OwnerId == owner && t.ProjectId == id)
            .GroupBy(t => t.ProjectId).Select(g => new { total = g.Count(), completed = g.Count(t => t.CompletedAt != null) })
            .SingleOrDefaultAsync();
        return Results.Ok(counts ?? new { total = 0, completed = 0 });
    }

    private async Task<bool> ValidTags(Guid owner, Guid[] ids) =>
        await db.Tags.CountAsync(x => x.OwnerId == owner && ids.Contains(x.Id)) == ids.Length;

    private static void Bind(TaskItem t, Guid[] ids)
    {
        t.Tags.RemoveAll(x => !ids.Contains(x.TagId));
        foreach (var id in ids.Except(t.Tags.Select(x => x.TagId)).ToArray())
            t.Tags.Add(new TaskTag { OwnerId = t.OwnerId, TaskId = t.Id, TagId = id });
    }

    public async Task<IResult> Save(Guid owner, Guid? id, System.Text.Json.JsonElement body, string? version)
    {
        if (body.ValueKind != System.Text.Json.JsonValueKind.Object) return ApiErrors.Validation("请输入任务信息");
        bool Has(string key) => body.EnumerateObject().Any(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
        TaskEdit edit;
        try { edit = System.Text.Json.JsonSerializer.Deserialize<TaskEdit>(body, JsonOptions)!; }
        catch (System.Text.Json.JsonException) { return ApiErrors.Validation("任务字段格式错误"); }
        var t = id == null ? new TaskItem { OwnerId = owner, CreatedAt = Now }
            : await Owned(owner).SingleOrDefaultAsync(x => x.Id == id);
        if (t == null) return ApiErrors.NotFound();
        if (await Locked(t)) return ReadOnlyProject();
        if (id != null && !ETags.Matches(version, t.Version)) return ApiErrors.PreconditionFailed();
        var title = Has("title") ? edit.Title?.Trim() : t.Title;
        if (title is not { Length: > 0 and <= 200 }) return ApiErrors.Validation("标题须为 1–200 字符", "title");
        var planned = Has("plannedDate") ? edit.PlannedDate : t.PlannedDate;
        var due = Has("dueDate") ? edit.DueDate : t.DueDate;
        if (planned > due) return ApiErrors.Validation("开始日期不能晚于截止日期", "plannedDate");
        var allDay = Has("isAllDay") ? edit.IsAllDay : t.IsAllDay;
        static bool Parse(string? text, out TimeOnly? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (!TimeOnly.TryParseExact(text.Trim(), ["H:mm", "HH:mm", "HH:mm:ss"],
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time)
                || time.Second != 0) return false;
            value = time;
            return true;
        }
        if (!Parse(edit.StartTime, out var from) || !Parse(edit.DueTime, out var until))
            return ApiErrors.Validation("请按 HH:mm 填写时间");
        if (!Has("startTime")) from = planned == null || allDay ? null : t.StartTime;
        if (!Has("dueTime")) until = due == null || allDay ? null : t.DueTime;
        if ((from != null && planned == null) || (until != null && due == null))
            return ApiErrors.Validation("填写时间时请选择对应的日期");
        if (allDay && (from != null || until != null)) return ApiErrors.Validation("全天待办事项无需填写时间");
        if (planned == due && from >= until) return ApiErrors.Validation("截止时间须晚于开始时间");
        if (Has("categoryId"))
        {
            if (edit.CategoryId != null && !await db.ScheduleCategories.AnyAsync(c => c.OwnerId == owner && c.Id == edit.CategoryId))
                return ApiErrors.Validation("分类无效");
            t.CategoryId = edit.CategoryId;
        }
        t.StartTime = from;
        t.DueTime = until;
        t.IsAllDay = allDay;
        var project = Has("projectId") ? edit.ProjectId : t.ProjectId;
        var heading = Has("headingId") ? edit.HeadingId : project == t.ProjectId ? t.HeadingId : null;
        if (project != null && !await db.PersonalProjects.AnyAsync(p =>
            p.Id == project && p.OwnerId == owner && p.Status == "ACTIVE"))
            return ApiErrors.Validation("目标项目不可用", "projectId");
        if (heading != null && (heading != t.HeadingId || project != t.ProjectId) && !await db.ProjectHeadings.AnyAsync(h =>
            h.Id == heading && h.ProjectId == project && !h.Archived))
            return ApiErrors.Validation("请选择目标项目下的有效分组", "headingId");
        if (Has("tagIds"))
        {
            var ids = edit.TagIds?.Distinct().ToArray();
            if (ids == null || !await ValidTags(owner, ids)) return ApiErrors.Validation("标签无效", "tagIds");
            Bind(t, ids);
        }
        if (Has("checklist") && !ApplyChecklist(t, edit.Checklist))
            return ApiErrors.Validation("请填写有效的清单内容");
        t.Title = title;
        t.PlannedDate = planned;
        t.DueDate = due;
        t.ProjectId = project;
        t.HeadingId = heading;
        if (Has("note")) t.Note = edit.Note;
        if (Has("isSomeday")) t.IsSomeday = edit.IsSomeday;
        if (id == null) db.Tasks.Add(t);
        else t.Version++;
        t.UpdatedAt = Now;
        await db.SaveChangesAsync();
        return Reply(t, Detail(t), id == null ? 201 : 200);
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);

    public async Task<IResult> Complete(Guid owner, Guid id, CompletionRequest input)
    {
        var t = await Owned(owner).SingleOrDefaultAsync(x => x.Id == id);
        if (t == null) return ApiErrors.NotFound();
        if (await Locked(t)) return ReadOnlyProject();
        Guid? nextInstanceId = null;
        if (input.Completed != (t.CompletedAt != null))
        {
            t.CompletedAt = input.Completed ? Now : null;
            t.UpdatedAt = Now;
            if (input.Completed) nextInstanceId = await NextInstance(t);
            await db.SaveChangesAsync();
        }
        return Reply(t, new { t.Id, t.CompletedAt, t.Version, nextInstanceId });
    }

    public async Task<IResult> Delete(Guid owner, Guid id, string? version)
    {
        var t = await Owned(owner).SingleOrDefaultAsync(x => x.Id == id);
        if (t == null) return ApiErrors.NotFound();
        if (await Locked(t)) return ReadOnlyProject();
        if (!ETags.Matches(version, t.Version)) return ApiErrors.PreconditionFailed();
        t.DeletedAt = t.UpdatedAt = Now;
        var rule = await db.Rules.SingleOrDefaultAsync(r => r.SourceTaskId == id && r.OwnerId == owner);
        if (rule != null) rule.Active = false;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
