using Dayline.Api.Common;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

/// <summary>
/// 七大智能视图（设计 §7.2；UC25、UC26、UC30）：只读投影，直读原表，不维护副本。
/// 均限本人（ownerId == actorId）且已删除任务由全局过滤器排除。
/// </summary>
public sealed class SmartViewService(DaylineDbContext db, TimeProvider clock)
{
    public const int DueSoonDays = 3;       // 临期阈值 K（默认 3 天）
    public const int UpcomingDays = 14;     // upcoming 默认覆盖未来 14 天

    private static readonly string[] ValidViews =
        { "today", "upcoming", "deadlines", "inbox", "anytime", "someday", "logbook" };

    private static object TaskRow(TaskItem t) => new
    {
        t.Id, t.Title, t.Note, t.ProjectId, t.HeadingId, t.PlannedDate, t.DueDate, t.IsSomeday, t.StartTime, t.DueTime, t.IsAllDay, t.CategoryId,
        t.CompletedAt, t.Version, t.RuleId, t.CycleDate
    };

    private static object ScheduleRow(PersonalSchedule s) => new
    {
        s.Id, s.Title, s.Description, s.StartAt, s.EndAt, s.CompletedAt, s.CategoryId, s.Version
    };

    public async Task<IResult> GetAsync(ActorContext actor, string view, string? timeZone, int? days, CancellationToken ct = default)
    {
        var name = (view ?? string.Empty).Trim().ToLowerInvariant();
        if (!ValidViews.Contains(name)) return ApiErrors.NotFound("未知的视图名。");

        TimeZoneInfo tz;
        try { tz = LocalDateRangeResolver.ResolveTimeZone(string.IsNullOrWhiteSpace(timeZone) ? actor.TimeZone : timeZone!); }
        catch (ArgumentException ex) { return ApiErrors.Validation(ex.Message, "timeZone"); }

        var today = LocalDateRangeResolver.ToLocalDate(clock.GetUtcNow().UtcDateTime, tz);
        var owner = actor.UserId;

        switch (name)
        {
            case "today": return await TodayAsync(owner, today, tz, ct);
            case "upcoming": return await UpcomingAsync(owner, today, tz, Math.Clamp(days ?? UpcomingDays, 1, 60), ct);
            case "deadlines": return await DeadlinesAsync(owner, today, ct);
            case "inbox": return await InboxAsync(owner, ct);
            case "anytime": return await AnytimeAsync(owner, ct);
            case "someday": return await SomedayAsync(owner, ct);
            default: return await LogbookAsync(owner, ct);
        }
    }

    private async Task<IResult> TodayAsync(Guid owner, DateOnly today, TimeZoneInfo tz, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt == null
                        && (t.PlannedDate == today || t.DueDate == today || (t.PlannedDate < today && t.DueDate > today)))
            .OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id)
            .ToListAsync(ct);

        var (startUtc, nextStartUtc) = LocalDateRangeResolver.RangeUtc(today, tz);
        var schedules = await db.PersonalSchedules.AsNoTracking()
            .Where(s => !db.Tasks.IgnoreQueryFilters().Any(t => t.Id == s.Id) && s.OwnerId == owner && s.StartAt < nextStartUtc && s.EndAt > startUtc)
            .OrderBy(s => s.StartAt).ThenBy(s => s.Id).ToListAsync(ct);

        var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, tz));
        var overdueCount = await db.Tasks.CountAsync(t => t.OwnerId == owner && t.CompletedAt == null
            && (t.DueDate < today || (t.DueDate == today && t.DueTime < time)), ct);
        var dueSoonCount = await db.Tasks.CountAsync(t => t.OwnerId == owner && t.CompletedAt == null
            && (t.DueDate > today || (t.DueDate == today && (t.DueTime == null || t.DueTime >= time)))
            && t.DueDate <= today.AddDays(DueSoonDays), ct);
        var inboxCount = await db.Tasks.CountAsync(t => t.OwnerId == owner && t.ProjectId == null
            && t.CompletedAt == null && t.PlannedDate == null && !t.IsSomeday, ct);

        return Results.Ok(new
        {
            view = "today",
            date = today.ToString("yyyy-MM-dd"),
            tasks = tasks.Select(TaskRow),
            schedules = schedules.Select(ScheduleRow),
            overdueCount, dueSoonCount, inboxCount
        });
    }

    private async Task<IResult> UpcomingAsync(Guid owner, DateOnly today, TimeZoneInfo tz, int days, CancellationToken ct)
    {
        var end = today.AddDays(days);
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt == null
                        && ((t.PlannedDate != null && t.PlannedDate > today && t.PlannedDate <= end)
                            || (t.DueDate != null && t.DueDate > today && t.DueDate <= end)))
            .ToListAsync(ct);

        var buckets = new Dictionary<DateOnly, List<object>>();
        foreach (var t in tasks)
        {
            var date = (t.PlannedDate is { } p && p > today && p <= end) ? p : t.DueDate!.Value;
            if (!buckets.TryGetValue(date, out var list)) buckets[date] = list = new();
            list.Add(TaskRow(t));
        }

        var (startUtc, _) = LocalDateRangeResolver.RangeUtc(today, tz);
        var endUtc = LocalDateRangeResolver.DayStartUtc(end.AddDays(1), tz);
        var schedules = await db.PersonalSchedules.AsNoTracking()
            .Where(s => !db.Tasks.IgnoreQueryFilters().Any(t => t.Id == s.Id) && s.OwnerId == owner && s.StartAt < endUtc && s.EndAt > startUtc)
            .OrderBy(s => s.StartAt).ToListAsync(ct);
        foreach (var s in schedules)
        {
            var localStart = LocalDateRangeResolver.ToLocalDate(s.StartAt, tz);
            var date = localStart <= today ? today : localStart;
            if (!buckets.TryGetValue(date, out var list)) buckets[date] = list = new();
            list.Add(ScheduleRow(s));
        }

        // 启用中的 RecurrenceRule.nextCycleDate 在未来区间内、且同周期实例尚未生成时，给出虚拟计划预览项（避免重复）
        var previews = await (
            from r in db.Rules.AsNoTracking()
            join src in db.Tasks.AsNoTracking() on r.SourceTaskId equals src.Id
            where r.OwnerId == owner && r.Active && r.NextCycleDate != null
                  && r.NextCycleDate > today && r.NextCycleDate <= end
            select new { r.Id, r.NextCycleDate, src.Title, src.ProjectId }
        ).ToListAsync(ct);
        foreach (var pv in previews)
        {
            var exists = await db.Tasks.IgnoreQueryFilters().AnyAsync(t =>
                t.OwnerId == owner && t.RuleId == pv.Id && t.CycleDate == pv.NextCycleDate, ct);
            if (exists) continue;
            var date = pv.NextCycleDate!.Value;
            if (!buckets.TryGetValue(date, out var list)) buckets[date] = list = new();
            list.Add(new
            {
                type = "recurrence-preview", ruleId = pv.Id, title = pv.Title,
                plannedDate = date, projectId = pv.ProjectId
            });
        }

        return Results.Ok(new
        {
            view = "upcoming",
            from = today.AddDays(1).ToString("yyyy-MM-dd"),
            to = end.ToString("yyyy-MM-dd"),
            buckets = buckets.OrderBy(k => k.Key).Select(k => new { date = k.Key.ToString("yyyy-MM-dd"), items = k.Value })
        });
    }

    private async Task<IResult> DeadlinesAsync(Guid owner, DateOnly today, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt == null && t.DueDate != null)
            .OrderBy(t => t.DueDate).ThenBy(t => t.PlannedDate).ThenBy(t => t.Id)
            .ToListAsync(ct);
        var items = tasks.Select(t => new
        {
            t.Id, t.Title, t.Note, t.ProjectId, t.HeadingId, t.PlannedDate, t.DueDate, t.IsSomeday, t.StartTime, t.DueTime, t.IsAllDay, t.CategoryId,
            t.CompletedAt, t.Version, t.RuleId, t.CycleDate,
            overdueDays = t.DueDate < today ? today.DayNumber - t.DueDate!.Value.DayNumber : (int?)null,
            daysLeft = t.DueDate >= today ? t.DueDate!.Value.DayNumber - today.DayNumber : (int?)null,
            dueSoon = t.DueDate >= today && t.DueDate <= today.AddDays(DueSoonDays)
        });
        return Results.Ok(new { view = "deadlines", items });
    }

    private async Task<IResult> InboxAsync(Guid owner, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.ProjectId == null && t.CompletedAt == null
                        && t.PlannedDate == null && !t.IsSomeday)
            .OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id).ToListAsync(ct);
        return Results.Ok(new { view = "inbox", items = tasks.Select(TaskRow), inboxCount = tasks.Count });
    }

    private async Task<IResult> AnytimeAsync(Guid owner, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt == null && !t.IsSomeday
                        && ((t.ProjectId == null && t.PlannedDate != null)
                            || db.PersonalProjects.Any(p => p.OwnerId == owner && p.Id == t.ProjectId && p.Status == "ACTIVE")))
            .OrderBy(t => t.ProjectId == null).ThenBy(t => t.ProjectId).ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);
        return Results.Ok(new { view = "anytime", items = tasks.Select(TaskRow) });
    }

    private async Task<IResult> SomedayAsync(Guid owner, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt == null && t.IsSomeday)
            .OrderByDescending(t => t.UpdatedAt).ThenBy(t => t.Id).ToListAsync(ct);
        return Results.Ok(new { view = "someday", items = tasks.Select(TaskRow) });
    }

    private async Task<IResult> LogbookAsync(Guid owner, CancellationToken ct)
    {
        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == owner && t.CompletedAt != null)
            .OrderByDescending(t => t.CompletedAt).ToListAsync(ct);
        var projects = await db.PersonalProjects.AsNoTracking()
            .Where(p => p.OwnerId == owner && (p.Status == "COMPLETED" || p.Status == "ARCHIVED"))
            .OrderByDescending(p => p.ClosedAt).ToListAsync(ct);

        var items = tasks.Select(t => new
        {
            type = "task", id = t.Id, title = t.Title, status = "DONE",
            at = t.CompletedAt, projectId = t.ProjectId, version = t.Version
        }).Concat(projects.Select(p => new
        {
            type = "project", id = p.Id, title = p.Title, status = p.Status,
            at = p.ClosedAt, projectId = (Guid?)p.Id, version = p.Version
        })).OrderByDescending(x => x.at).ToList();

        return Results.Ok(new { view = "logbook", items });
    }
}
