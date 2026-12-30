using Dayline.Api.Common;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public record RuleInput(string? Frequency, int IntervalCount, DateOnly? StartDate, DateOnly? EndDate, bool Active = true);

public sealed partial class TaskService
{
    public async Task<IResult> Recurrence(ActorContext actor, Guid id, RuleInput? input, string? version)
    {
        var t = await db.Tasks.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId);
        if (t == null) return ApiErrors.NotFound();
        var r = await db.Rules.SingleOrDefaultAsync(x => x.Id == t.RuleId && x.OwnerId == actor.UserId);
        if (input == null) return r == null ? Results.Ok(new { rule = (object?)null }) : Reply(r, new { rule = r });
        if (await Locked(t)) return ReadOnlyProject();
        if (r != null && r.SourceTaskId != id)
        {
            var source = await db.Tasks.SingleOrDefaultAsync(x => x.Id == r.SourceTaskId && x.OwnerId == actor.UserId);
            if (source == null || await Locked(source)) return ReadOnlyProject();
        }
        if (r != null && !ETags.Matches(version, r.Version)) return ApiErrors.PreconditionFailed();
        if (input.Frequency is not ("DAILY" or "WEEKLY" or "MONTHLY" or "YEARLY")
            || input.IntervalCount <= 0 || input.StartDate == null || input.EndDate < input.StartDate)
            return ApiErrors.Validation("请检查重复频率、正整数间隔和起止日期");
        TimeZoneInfo zone;
        try { zone = LocalDateRangeResolver.ResolveTimeZone(actor.TimeZone); }
        catch (ArgumentException) { return ApiErrors.Validation("无效时区"); }
        bool create = r == null;
        if (create)
        {
            r = new RecurrenceRule { SourceTaskId = id, OwnerId = actor.UserId };
            db.Rules.Add(r);
            t.RuleId = r.Id;
            t.CycleDate = input.StartDate;
            t.UpdatedAt = Now;
        }
        r!.TimeZone = actor.TimeZone;
        r.Frequency = input.Frequency;
        r.IntervalCount = input.IntervalCount;
        r.StartDate = input.StartDate.Value;
        r.EndDate = input.EndDate;
        r.Active = input.Active;
        var today = LocalDateRangeResolver.ToLocalDate(Now, zone);
        var boundary = create || today <= r.StartDate ? r.StartDate : today.AddDays(-1);
        r.NextCycleDate = r.Active ? CycleCalculator.Next(r, boundary) : null;
        await db.SaveChangesAsync();
        return Reply(r, new { rule = r }, create ? 201 : 200);
    }

    // Called under the same SQL transaction lock by completion and scheduled catch-up.
    public async Task<Guid?> EnsureCycle(Guid owner, Guid ruleId, DateOnly target)
    {
        var r = await db.Rules.SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == ruleId);
        if (r == null || !r.Active || target > r.EndDate) return null;
        var prior = await db.Tasks.IgnoreQueryFilters().SingleOrDefaultAsync(t =>
            t.OwnerId == owner && t.RuleId == ruleId && t.CycleDate == target);
        if (target != r.NextCycleDate) return prior?.DeletedAt == null ? prior?.Id : null;
        r.NextCycleDate = CycleCalculator.Next(r, target);
        if (prior != null) return prior.DeletedAt == null ? prior.Id : null;
        var source = await Owned(owner).SingleOrDefaultAsync(x => x.Id == r.SourceTaskId);
        if (source == null || await Locked(source))
        {
            r.Active = false;
            return null;
        }
        DateOnly? due = source.DueDate != null ? target : null;
        if (source.PlannedDate is DateOnly start && source.DueDate is DateOnly end)
        {
            var days = end.DayNumber - start.DayNumber;
            if (DateOnly.MaxValue.DayNumber - target.DayNumber >= days) due = target.AddDays(days);
        }
        var heading = source.HeadingId;
        if (heading != null && await db.ProjectHeadings.AnyAsync(h => h.Id == heading && h.Archived))
            heading = null;
        var task = new TaskItem
        {
            OwnerId = owner, ProjectId = source.ProjectId, HeadingId = heading,
            Title = source.Title, Note = source.Note, CreatedAt = Now, UpdatedAt = Now,
            RuleId = ruleId, CycleDate = target, PlannedDate = source.PlannedDate == null && due != null ? null : target, DueDate = due,
            StartTime = source.StartTime, DueTime = source.DueTime, IsAllDay = source.IsAllDay,
            CategoryId = source.CategoryId,
            Checklist = source.Checklist.Select(c => new ChecklistItem
                { Content = c.Content, SortOrder = c.SortOrder }).ToList()
        };
        Bind(task, source.Tags.Select(x => x.TagId).ToArray());
        db.Tasks.Add(task);
        return task.Id;
    }

    private async Task<Guid?> NextInstance(TaskItem t)
    {
        if (t.RuleId is not Guid id || t.CycleDate is not DateOnly cycle) return null;
        var r = await db.Rules.SingleAsync(x => x.Id == id && x.OwnerId == t.OwnerId);
        return r.Active && CycleCalculator.Next(r, cycle) is DateOnly target
            ? await EnsureCycle(t.OwnerId, id, target) : null;
    }
}
