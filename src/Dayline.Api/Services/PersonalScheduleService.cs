using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed class PersonalScheduleService
{
    private readonly DaylineDbContext _db;
    private readonly TimeProvider _clock;
    public PersonalScheduleService(DaylineDbContext db, TimeProvider clock) { _db = db; _clock = clock; }

    private DateTime NowUtc => _clock.GetUtcNow().UtcDateTime;

    public async Task<IResult> ListAsync(ActorContext actor, DateOnly date, string? timeZone, CancellationToken ct)
    {
        TimeZoneInfo tz;
        try { tz = LocalDateRangeResolver.ResolveTimeZone(string.IsNullOrWhiteSpace(timeZone) ? actor.TimeZone : timeZone!); }
        catch (ArgumentException ex) { return ApiErrors.Validation(ex.Message, "timeZone"); }

        var (startUtc, nextStartUtc) = LocalDateRangeResolver.RangeUtc(date, tz);
        var items = await _db.PersonalSchedules.AsNoTracking()
            .Where(s => s.OwnerId == actor.UserId && s.StartAt < nextStartUtc && s.EndAt > startUtc)
            .OrderBy(s => s.StartAt).ThenBy(s => s.Id)
            .Select(s => ToDto(s)).ToListAsync(ct);

        return Results.Json(new { items, nextCursor = (string?)null });
    }

    public async Task<IResult> GetAsync(ActorContext actor, Guid id, CancellationToken ct)
    {
        var s = await _db.PersonalSchedules.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        return WithETag(s.Version, ToDto(s));
    }

    public async Task<IResult> CreateAsync(ActorContext actor, CreatePersonalScheduleRequest req, CancellationToken ct)
    {
        var title = (req.Title ?? string.Empty).Trim();
        if (title.Length == 0) return ApiErrors.Validation("标题不能为空。", "title");
        if (title.Length > 200) return ApiErrors.Validation("标题不能超过 200 字符。", "title");
        if (req.StartAt is null || req.EndAt is null) return ApiErrors.Validation("开始与结束时间必填。", "startAt");
        var start = req.StartAt!.Value.UtcDateTime;
        var end = req.EndAt!.Value.UtcDateTime;
        if (!ScheduleRules.IsValidRange(start, end)) return ApiErrors.Validation("结束时间必须晚于开始时间。", "endAt");

        Guid? categoryId = req.CategoryId;
        if (categoryId is not null)
        {
            var owns = await _db.ScheduleCategories.AnyAsync(c => c.Id == categoryId && c.OwnerId == actor.UserId, ct);
            if (!owns) return ApiErrors.NotFound("分类不存在或无权访问。");
        }

        var now = NowUtc;
        var s = new PersonalSchedule
        {
            Id = Guid.NewGuid(), OwnerId = actor.UserId, Title = title, Description = req.Description,
            StartAt = start, EndAt = end, CategoryId = categoryId, CreatedAt = now, UpdatedAt = now, Version = 1
        };
        _db.PersonalSchedules.Add(s);
        await _db.SaveChangesAsync(ct);
        return WithETag(s.Version, ToDto(s), 201);
    }

    public async Task<IResult> PatchAsync(ActorContext actor, Guid id, PatchPersonalScheduleRequest req, string? ifMatch, CancellationToken ct)
    {
        var s = await _db.PersonalSchedules.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        if (!ETags.Matches(ifMatch, s.Version)) return ApiErrors.PreconditionFailed();

        var title = req.Title is null ? s.Title : req.Title.Trim();
        if (title.Length == 0) return ApiErrors.Validation("标题不能为空。", "title");
        if (title.Length > 200) return ApiErrors.Validation("标题不能超过 200 字符。", "title");

        var start = req.StartAt?.UtcDateTime ?? s.StartAt;
        var end = req.EndAt?.UtcDateTime ?? s.EndAt;
        if (!ScheduleRules.IsValidRange(start, end)) return ApiErrors.Validation("结束时间必须晚于开始时间。", "endAt");

        if (req.ClearCategory) s.CategoryId = null;
        else if (req.CategoryId is not null)
        {
            var owns = await _db.ScheduleCategories.AnyAsync(c => c.Id == req.CategoryId && c.OwnerId == actor.UserId, ct);
            if (!owns) return ApiErrors.NotFound("分类不存在或无权访问。");
            s.CategoryId = req.CategoryId;
        }
        if (req.Description is not null) s.Description = req.Description;

        s.Title = title; s.StartAt = start; s.EndAt = end; s.UpdatedAt = NowUtc; s.Version++;
        await _db.SaveChangesAsync(ct);
        return WithETag(s.Version, ToDto(s));
    }

    public async Task<IResult> DeleteAsync(ActorContext actor, Guid id, string? ifMatch, CancellationToken ct)
    {
        var s = await _db.PersonalSchedules.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        if (!ETags.Matches(ifMatch, s.Version)) return ApiErrors.PreconditionFailed();
        _db.PersonalSchedules.Remove(s);
        await _db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>手动标记完成；幂等，重复提交保留首次完成时间（AT-UC24）。</summary>
    public async Task<IResult> CompleteAsync(ActorContext actor, Guid id, bool completed, CancellationToken ct)
    {
        var s = await _db.PersonalSchedules.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        if (completed) s.MarkCompleted(NowUtc); else s.Reopen();
        s.UpdatedAt = NowUtc; s.Version++;
        await _db.SaveChangesAsync(ct);
        return WithETag(s.Version, ToDto(s));
    }

    internal static PersonalScheduleDto ToDto(PersonalSchedule s) => new(
        s.Id, s.Title, s.Description, s.StartAt, s.EndAt, s.CompletedAt, s.CategoryId, s.Version, s.CreatedAt, s.UpdatedAt);

    private static IResult WithETag(long version, object body, int status = 200)
    {
        var http = Results.Json(body, statusCode: status);
        return new ETagResult(http, ETags.Format(version));
    }
}

/// <summary>在 JSON 响应上附加 ETag 响应头的包装。</summary>
public sealed class ETagResult : IResult
{
    private readonly IResult _inner;
    private readonly string _etag;
    public ETagResult(IResult inner, string etag) { _inner = inner; _etag = etag; }

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.Headers.ETag = _etag;
        await _inner.ExecuteAsync(httpContext);
    }
}
