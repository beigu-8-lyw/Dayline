using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>日程分类（UC43；AT-UC43）。</summary>
public class ScheduleCategoryServiceTests
{
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };
    private static (ScheduleCategoryService Svc, TestDb T) New()
    {
        var t = new TestDb();
        return (new ScheduleCategoryService(t.Db), t);
    }

    [Fact]
    public async Task 同名分类返回409()
    {
        var (svc, t) = New();
        using var _t = t;
        var first = await svc.CreateAsync(Actor(TestDb.UserA), new ScheduleCategoryRequest("工作", null, 0), default);
        var second = await svc.CreateAsync(Actor(TestDb.UserA), new ScheduleCategoryRequest(" 工作 ", null, 1), default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(first)).Status);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(second)).Status);
    }

    [Fact]
    public async Task 名称去空白后须为1到50字符()
    {
        var (svc, t) = New();
        using var _t = t;
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new ScheduleCategoryRequest("   ", null, 0), default))).Status);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new ScheduleCategoryRequest(new string('x', 51), null, 0), default))).Status);
    }

    [Fact]
    public async Task 删除分类后两条日程变为未分类且原标识不变()
    {
        var (svc, t) = New();
        using var _t = t;
        var created = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new ScheduleCategoryRequest("工作", "#2563EB", 0), default));
        var catId = Guid.Parse(created.Json.GetProperty("id").GetString()!);

        var now = DateTime.UtcNow;
        var s1 = new PersonalSchedule { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "一", StartAt = now, EndAt = now.AddHours(1), CategoryId = catId, CreatedAt = now, UpdatedAt = now, Version = 1 };
        var s2 = new PersonalSchedule { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "二", StartAt = now, EndAt = now.AddHours(1), CategoryId = catId, CreatedAt = now, UpdatedAt = now, Version = 1 };
        t.Db.PersonalSchedules.AddRange(s1, s2);
        t.Db.SaveChanges();

        var del = await svc.DeleteAsync(Actor(TestDb.UserA), catId, default);
        Assert.Equal(204, (await ResultProbe.ExecuteAsync(del)).Status);

        var rows = await t.Db.PersonalSchedules.OrderBy(x => x.Title).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Null(r.CategoryId));
        Assert.Contains(rows, r => r.Id == s1.Id);
        Assert.Contains(rows, r => r.Id == s2.Id);
        Assert.Equal(0, await t.Db.ScheduleCategories.CountAsync());
    }

    [Fact]
    public async Task 不能绑定或删除他人分类()
    {
        var (svc, t) = New();
        using var _t = t;
        var created = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserB), new ScheduleCategoryRequest("B的工作", null, 0), default));
        var catId = Guid.Parse(created.Json.GetProperty("id").GetString()!);
        var now = DateTime.UtcNow;
        var s = new PersonalSchedule { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "一", StartAt = now, EndAt = now.AddHours(1), CreatedAt = now, UpdatedAt = now, Version = 1 };
        t.Db.PersonalSchedules.Add(s);
        t.Db.SaveChanges();

        // A 创建日程时试图绑定 B 的分类 → 404
        var psvc = new PersonalScheduleService(t.Db, new FakeClock(new DateTimeOffset(2026, 12, 20, 4, 0, 0, TimeSpan.Zero)));
        var bind = await psvc.CreateAsync(Actor(TestDb.UserA), new CreatePersonalScheduleRequest(
            "试图绑定", new DateTimeOffset(2026, 12, 20, 5, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 6, 0, 0, TimeSpan.Zero), null, catId), default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(bind)).Status);

        // A 不能删除 B 的分类
        var del = await svc.DeleteAsync(Actor(TestDb.UserA), catId, default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(del)).Status);
    }
}
