using System.Text.Json;
using Dayline.Api.Common;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

/// <summary>
/// UC27 全局快速搜索（设计 §7.4）：快捷查询词路由 + 本人资源的子串匹配。
/// 只检索 ownerId == actorId 的数据，跨账号零泄露；已删除任务不出现（全局过滤器）。
/// </summary>
public sealed class SearchService(DaylineDbContext db, TimeProvider clock)
{
    private static string Subtitle(string type, string? extra = null) => extra ?? type;

    public async Task<IResult> SearchAsync(ActorContext actor, string? q, CancellationToken ct = default)
    {
        var query = (q ?? string.Empty).Trim();
        if (query.Length == 0) return Results.Ok(new { kind = "RESULTS", items = Array.Empty<object>() });

        var tz = LocalDateRangeResolver.ResolveTimeZone(actor.TimeZone);
        var today = LocalDateRangeResolver.ToLocalDate(clock.GetUtcNow().UtcDateTime, tz);

        // ---------- 快捷查询词（精确匹配） ----------
        if (query == "明天")
            return Results.Ok(new { kind = "SHORTCUT", targetView = "upcoming", anchorDate = today.AddDays(1).ToString("yyyy-MM-dd") });

        if (query == "截止日期")
            return Results.Ok(new { kind = "SHORTCUT", targetView = "deadlines" });

        if (query == "重复")
        {
            var recurring = await (
                from t in db.Tasks
                join r in db.Rules on t.RuleId equals r.Id
                where t.OwnerId == actor.UserId && r.OwnerId == actor.UserId && r.Active
                orderby t.Title, t.Id
                select new
                {
                    type = "task", id = t.Id, title = t.Title,
                    subtitle = "重复任务", projectId = t.ProjectId
                }).Take(200).ToListAsync(ct);
            return Results.Ok(new { kind = "SHORTCUT", targetView = "recurring", items = recurring });
        }

        // ---------- 普通全局关键词：本人资源子串匹配 ----------
        var items = new List<object>();
        var lower = query.ToLowerInvariant();

        var projects = await db.PersonalProjects.AsNoTracking()
            .Where(p => p.OwnerId == actor.UserId && p.Status == "ACTIVE"
                        && (p.Title.ToLower().Contains(lower) || (p.Goal != null && p.Goal.ToLower().Contains(lower))))
            .OrderBy(p => p.Title).Take(50).ToListAsync(ct);
        items.AddRange(projects.Select(p => new { type = "project", id = p.Id, title = p.Title, subtitle = "个人项目", projectId = p.Id }));

        var headings = await (
            from h in db.ProjectHeadings
            join p in db.PersonalProjects on h.ProjectId equals p.Id
            where p.OwnerId == actor.UserId && !h.Archived && h.Title.ToLower().Contains(lower)
            orderby h.Title
            select new { h.Id, h.Title, h.ProjectId }).Take(50).ToListAsync(ct);
        items.AddRange(headings.Select(h => new { type = "heading", id = h.Id, title = h.Title, subtitle = "项目分组", projectId = (Guid?)h.ProjectId }));

        var tasks = await db.Tasks.AsNoTracking()
            .Where(t => t.OwnerId == actor.UserId
                        && (t.Title.ToLower().Contains(lower) || (t.Note != null && t.Note.ToLower().Contains(lower))))
            .OrderByDescending(t => t.CreatedAt).Take(50).ToListAsync(ct);
        items.AddRange(tasks.Select(t => new { type = "task", id = t.Id, title = t.Title, subtitle = "任务", projectId = t.ProjectId }));

        var tags = await db.Tags.AsNoTracking()
            .Where(t => t.OwnerId == actor.UserId && t.Name.ToLower().Contains(lower))
            .OrderBy(t => t.Name).Take(50).ToListAsync(ct);
        items.AddRange(tags.Select(t => new { type = "tag", id = t.Id, title = t.Name, subtitle = "标签", projectId = (Guid?)null }));

        return Results.Ok(new { kind = "RESULTS", items });
    }
}
