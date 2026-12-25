using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>个人日程服务（UC20–UC24；AT-UC20~24）。</summary>
public class PersonalScheduleServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (PersonalScheduleService Svc, TestDb T, FakeClock Clock) New()
    {
        var t = new TestDb();
        var clock = new FakeClock(T0);
        return (new PersonalScheduleService(t.Db, clock), t, clock);
    }

    [Fact]
    public async Task 编辑日程可显式清除分类()
    {
        var (svc, t, _) = New();
        using var db = t;
        var user = Actor(TestDb.UserA);
        await svc.CreateAsync(user, new("会议", T0, T0.AddHours(1), null, null), default);
        var item = t.Db.PersonalSchedules.Single();
        item.CategoryId = Guid.NewGuid();
        await svc.PatchAsync(user, item.Id, new() { Title = "周会" }, "\"1\"", default);
        Assert.NotNull(item.CategoryId);
        await svc.PatchAsync(user, item.Id, new() { ClearCategory = true }, "\"2\"", default);
        Assert.Null(item.CategoryId);
    }

    [Fact]
    public async Task 创建合法时段返回201并带ETag()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var res = await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "会议", T0.AddHours(1), T0.AddHours(2), "说明", null), default);
        var (status, body, etag) = await ResultProbe.ExecuteAsync(res, true);
        Assert.Equal(201, status);
        Assert.False(string.IsNullOrEmpty(etag));
        Assert.Contains("\"title\":\"会议\"", body);
    }

    [Fact]
    public async Task 结束不晚于开始返回422()
    {
        var (svc, t, _) = New();
        using var _t = t;
        var res = await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "会议", T0.AddHours(2), T0.AddHours(2), null, null), default);
        var p = await ResultProbe.ExecuteAsync(res);
        Assert.Equal(422, p.Status);
    }

    [Fact]
    public async Task 跨午夜日程在相交的两个自然日都能查到()
    {
        var (svc, t, _) = New();
        using var _t = t;
        // 本地 2026-12-20 23:30 → 12-21 00:30 = UTC 15:30 → 16:30
        var res = await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "跨午夜", new DateTimeOffset(2026, 12, 20, 15, 30, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 16, 30, 0, TimeSpan.Zero), null, null), default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(res)).Status);

        var day1 = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 20), null, default));
        var day2 = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 21), null, default));
        Assert.Equal(1, day1.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(1, day2.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(day1.Json.GetProperty("items")[0].GetProperty("id").GetString(),
                     day2.Json.GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task 结束恰为次日零点的不在次日出现()
    {
        var (svc, t, _) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "到午夜", new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 16, 0, 0, TimeSpan.Zero), null, null), default);

        var day2 = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 21), null, default));
        Assert.Equal(0, day2.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 编辑时携带旧版本返回412()
    {
        var (svc, t, _) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "原", T0.AddHours(1), T0.AddHours(2), null, null), default);
        var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 20), null, default));
        var id = Guid.Parse(list.Json.GetProperty("items")[0].GetProperty("id").GetString()!);

        var res = await svc.PatchAsync(Actor(TestDb.UserA), id, new PatchPersonalScheduleRequest { Title = "新" }, "\"99\"", default);
        Assert.Equal(412, (await ResultProbe.ExecuteAsync(res)).Status);
    }

    [Fact]
    public async Task 编辑后移到次日_原日期不再出现_次日出现同一条()
    {
        var (svc, t, _) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "原", new DateTimeOffset(2026, 12, 20, 2, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 3, 0, 0, TimeSpan.Zero), null, null), default);
        var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 20), null, default));
        var id = Guid.Parse(list.Json.GetProperty("items")[0].GetProperty("id").GetString()!);

        var res = await svc.PatchAsync(Actor(TestDb.UserA), id, new PatchPersonalScheduleRequest
        {
            StartAt = new DateTimeOffset(2026, 12, 21, 2, 0, 0, TimeSpan.Zero),
            EndAt = new DateTimeOffset(2026, 12, 21, 3, 0, 0, TimeSpan.Zero)
        }, "\"1\"", default);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(res)).Status);

        var oldDay = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 20), null, default));
        var newDay = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), new DateOnly(2026, 12, 21), null, default));
        Assert.Equal(0, oldDay.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(id.ToString(), newDay.Json.GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task 他人不能读取或标记他人日程()
    {
        var (svc, t, _) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "我的", T0.AddHours(1), T0.AddHours(2), null, null), default);
        var id = t.Db.PersonalSchedules.Single().Id;

        var get = await svc.GetAsync(Actor(TestDb.UserB), id, default);
        var complete = await svc.CompleteAsync(Actor(TestDb.UserB), id, true, default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(get)).Status);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(complete)).Status);
    }

    [Fact]
    public async Task 标记完成幂等且保留首次完成时间()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "完成", T0.AddHours(1), T0.AddHours(2), null, null), default);
        var id = t.Db.PersonalSchedules.Single().Id;

        var first = await svc.CompleteAsync(Actor(TestDb.UserA), id, true, default);
        var firstBody = await ResultProbe.ExecuteAsync(first);
        var firstAt = firstBody.Json.GetProperty("completedAt").GetString();

        clock.Advance(TimeSpan.FromMinutes(30));
        var second = await svc.CompleteAsync(Actor(TestDb.UserA), id, true, default);
        var secondBody = await ResultProbe.ExecuteAsync(second);
        Assert.Equal(firstAt, secondBody.Json.GetProperty("completedAt").GetString());
        Assert.Equal(200, secondBody.Status);
    }

    [Fact]
    public async Task 删除后详情返回404()
    {
        var (svc, t, _) = New();
        using var _t = t;
        await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "删", T0.AddHours(1), T0.AddHours(2), null, null), default);
        var id = t.Db.PersonalSchedules.Single().Id;

        var del = await svc.DeleteAsync(Actor(TestDb.UserA), id, "\"1\"", default);
        Assert.Equal(204, (await ResultProbe.ExecuteAsync(del)).Status);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserA), id, default))).Status);
    }

    [Fact]
    public async Task 分类归属他人返回404()
    {
        var (svc, t, _) = New();
        using var _t = t;
        t.Db.ScheduleCategories.Add(new Dayline.Domain.Entities.ScheduleCategory
        { Id = Guid.NewGuid(), OwnerId = TestDb.UserB, Name = "B的分类", Version = 1 });
        t.Db.SaveChanges();
        var otherCategory = t.Db.ScheduleCategories.Single().Id;

        var res = await svc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "会议", T0.AddHours(1), T0.AddHours(2), null, otherCategory), default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(res)).Status);
    }
}
