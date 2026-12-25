using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>日程提醒（UC44–UC45；AT-UC44、AT-UC45）。</summary>
public class ReminderServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (ReminderService Svc, TestDb T, FakeClock Clock) New()
    {
        var t = new TestDb();
        var clock = new FakeClock(T0);
        return (new ReminderService(t.Db, clock), t, clock);
    }

    private static PersonalSchedule SeedSchedule(TestDb t, Guid owner, DateTime start, DateTime end, DateTime? completedAt = null)
    {
        var s = new PersonalSchedule
        {
            Id = Guid.NewGuid(), OwnerId = owner, Title = "日程", StartAt = start, EndAt = end,
            CompletedAt = completedAt, CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime, Version = 1
        };
        t.Db.PersonalSchedules.Add(s);
        t.Db.SaveChanges();
        return s;
    }

    [Fact]
    public async Task 待提醒列表仅对本人可见且排除取消项()
    {
        var (svc, t, _) = New();
        using var db = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        var user = Actor(TestDb.UserA);
        await svc.CreateAsync(user, s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.PendingAsync(Actor(TestDb.UserB), s.Id, default))).Status);
        async Task<int> Count() => (await ResultProbe.ExecuteAsync(await svc.PendingAsync(user, s.Id, default)))
            .Json.GetProperty("items").GetArrayLength();
        Assert.Equal(1, await Count());
        await svc.DeleteAsync(user, t.Db.ScheduleReminders.Single().Id, default);
        Assert.Equal(0, await Count());
    }

    [Fact]
    public async Task 同刻重复设置只保留一条()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        var remind = T0.AddHours(1);

        var first = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(remind), default);
        var second = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(remind), default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(first)).Status);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(second)).Status);
        Assert.Equal(1, await t.Db.ScheduleReminders.CountAsync());
    }

    [Fact]
    public async Task 提醒时间必须晚于现在且不晚于开始()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);

        var past = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddMinutes(-1)), default);
        var afterStart = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(3)), default);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(past)).Status);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(afterStart)).Status);
    }

    [Fact]
    public async Task 已完成日程不再设置提醒()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime, completedAt: T0.UtcDateTime);
        var res = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(res)).Status);
    }

    [Fact]
    public async Task 到期领取返回提醒_第二次领取为空()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);

        clock.Advance(TimeSpan.FromMinutes(61)); // 到期
        var first = await ResultProbe.ExecuteAsync(await svc.ClaimAsync(Actor(TestDb.UserA), default));
        Assert.Equal(1, first.Json.GetProperty("items").GetArrayLength());

        var second = await ResultProbe.ExecuteAsync(await svc.ClaimAsync(Actor(TestDb.UserA), default));
        Assert.Equal(0, second.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 其他账号领不到我的提醒()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        clock.Advance(TimeSpan.FromMinutes(61));

        var other = await ResultProbe.ExecuteAsync(await svc.ClaimAsync(Actor(TestDb.UserB), default));
        Assert.Equal(0, other.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 已取消或已完成的日程不会被领取()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        clock.Advance(TimeSpan.FromMinutes(61));

        var sch = await t.Db.PersonalSchedules.FirstAsync(x => x.Id == s.Id);
        sch.CompletedAt = T0.UtcDateTime;
        await t.Db.SaveChangesAsync();

        var claimed = await ResultProbe.ExecuteAsync(await svc.ClaimAsync(Actor(TestDb.UserA), default));
        Assert.Equal(0, claimed.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 取消提醒后不再被领取()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        var rid = t.Db.ScheduleReminders.Single().Id;

        var del = await svc.DeleteAsync(Actor(TestDb.UserA), rid, default);
        Assert.Equal(204, (await ResultProbe.ExecuteAsync(del)).Status);

        clock.Advance(TimeSpan.FromMinutes(61));
        var claimed = await ResultProbe.ExecuteAsync(await svc.ClaimAsync(Actor(TestDb.UserA), default));
        Assert.Equal(0, claimed.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 取消后重新设置可复用原记录()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var s = SeedSchedule(t, TestDb.UserA, T0.AddHours(2).UtcDateTime, T0.AddHours(3).UtcDateTime);
        await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        var rid = t.Db.ScheduleReminders.Single().Id;
        await svc.DeleteAsync(Actor(TestDb.UserA), rid, default);

        var again = await svc.CreateAsync(Actor(TestDb.UserA), s.Id, new CreateReminderRequest(T0.AddHours(1)), default);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(again)).Status);
        Assert.Equal(1, await t.Db.ScheduleReminders.CountAsync());
        Assert.Equal(ReminderStatus.PENDING, t.Db.ScheduleReminders.Single().Status);
    }
}
