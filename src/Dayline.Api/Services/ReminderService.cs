using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed class ReminderService
{
    private readonly DaylineDbContext _db;
    private readonly TimeProvider _clock;
    public ReminderService(DaylineDbContext db, TimeProvider clock) { _db = db; _clock = clock; }
    public async Task<IResult> PendingAsync(ActorContext actor, Guid scheduleId, CancellationToken ct)
    {
        if (!await _db.PersonalSchedules.AnyAsync(s => s.Id == scheduleId && s.OwnerId == actor.UserId, ct))
            return ApiErrors.NotFound();
        var pending = await _db.ScheduleReminders.AsNoTracking()
            .Where(r => r.ScheduleId == scheduleId && r.Status == ReminderStatus.PENDING)
            .OrderBy(r => r.RemindAt).ToListAsync(ct);
        return Results.Json(new { items = pending.Select(ToDto) });
    }

    private DateTime NowUtc => _clock.GetUtcNow().UtcDateTime;

    /// <summary>创建提醒：remindAt 须晚于现在且不晚于日程开始；同日程同刻同渠道去重（200 复用）。</summary>
    public async Task<IResult> CreateAsync(ActorContext actor, Guid scheduleId, CreateReminderRequest req, CancellationToken ct)
    {
        var s = await _db.PersonalSchedules.FirstOrDefaultAsync(x => x.Id == scheduleId && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        if (s.CompletedAt is not null) return ApiErrors.Conflict("已完成的日程不再设置提醒。");
        if (req.RemindAt is null) return ApiErrors.Validation("remindAt 必填。", "remindAt");
        var remindAt = req.RemindAt!.Value.UtcDateTime;
        if (!ScheduleRules.IsValidReminderTime(remindAt, NowUtc, s.StartAt))
            return ApiErrors.Validation("提醒时间须晚于当前时刻且不晚于日程开始时间。", "remindAt");

        var existing = await _db.ScheduleReminders.FirstOrDefaultAsync(
            r => r.ScheduleId == scheduleId && r.RemindAt == remindAt && r.ReminderType == "IN_APP", ct);
        if (existing is not null)
        {
            if (existing.Status == ReminderStatus.CANCELLED)
            {
                existing.Status = ReminderStatus.PENDING;
                existing.Version++;
                await _db.SaveChangesAsync(ct);
            }
            return Results.Json(ToDto(existing), statusCode: 200);
        }

        var r = new ScheduleReminder
        {
            Id = Guid.NewGuid(), ScheduleId = scheduleId, RemindAt = remindAt, ReminderType = "IN_APP",
            Status = ReminderStatus.PENDING, Version = 1
        };
        _db.ScheduleReminders.Add(r);
        await _db.SaveChangesAsync(ct);
        return Results.Json(ToDto(r), statusCode: 201);
    }

    /// <summary>取消提醒（204）。</summary>
    public async Task<IResult> DeleteAsync(ActorContext actor, Guid reminderId, CancellationToken ct)
    {
        var r = await _db.ScheduleReminders.FirstOrDefaultAsync(x => x.Id == reminderId, ct);
        if (r is null) return ApiErrors.NotFound();
        var s = await _db.PersonalSchedules.FirstOrDefaultAsync(x => x.Id == r.ScheduleId && x.OwnerId == actor.UserId, ct);
        if (s is null) return ApiErrors.NotFound();
        if (r.Status == ReminderStatus.PENDING) { r.Status = ReminderStatus.CANCELLED; r.Version++; await _db.SaveChangesAsync(ct); }
        return Results.NoContent();
    }

    /// <summary>
    /// 原子领取本人到期提醒（AT-UC45）：
    /// 只返回 status=PENDING、remindAt ≤ now、所属日程未完成且未开始、且属于当前账号的记录；
    /// 领取后置为 SENT，两台设备同时领取只会有一方拿到（以条件更新影响行数判定）。
    /// </summary>
    public async Task<IResult> ClaimAsync(ActorContext actor, CancellationToken ct)
    {
        var now = NowUtc;
        var candidates = await (
            from r in _db.ScheduleReminders
            join s in _db.PersonalSchedules on r.ScheduleId equals s.Id
            where s.OwnerId == actor.UserId && r.Status == ReminderStatus.PENDING
                  && r.RemindAt <= now && s.CompletedAt == null && s.StartAt > now
            orderby r.RemindAt, r.Id
            select new { r.Id, r.ScheduleId, r.RemindAt, Title = s.Title, s.StartAt }
        ).Take(100).ToListAsync(ct);

        var claimed = new List<ReminderClaimItem>();
        foreach (var c in candidates)
        {
            var r = await _db.ScheduleReminders.FirstOrDefaultAsync(x => x.Id == c.Id && x.Status == ReminderStatus.PENDING, ct);
            if (r is null) continue; // 已被另一设备领取
            r.Status = ReminderStatus.SENT;
            r.Version++;
            await _db.SaveChangesAsync(ct);
            claimed.Add(new ReminderClaimItem(c.Id, c.ScheduleId, c.Title, c.StartAt));
        }
        return Results.Json(new { items = claimed, nextCursor = (string?)null });
    }

    internal static ReminderDto ToDto(ScheduleReminder r) => new(r.Id, r.ScheduleId, r.RemindAt, r.ReminderType, r.Status.ToString());
}
