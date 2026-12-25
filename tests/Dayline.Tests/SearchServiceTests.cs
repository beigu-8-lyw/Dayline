using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>UC27 全局快速搜索（AT-UC27、BR18）。</summary>
public class SearchServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (SearchService Svc, TestDb T) New()
    {
        var t = new TestDb();
        return (new SearchService(t.Db, new FakeClock(T0)), t);
    }

    private static void Seed(TestDb t)
    {
        t.Db.PersonalProjects.Add(new PersonalProject { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "课程设计" });
        t.Db.Tags.Add(new Tag { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Name = "课程" });
        t.Db.Tasks.Add(new TaskItem
        {
            Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "准备课程演示",
            Note = "课程设计", CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime
        });
        // 他人数据（不应出现在 A 的搜索结果里）
        t.Db.Tasks.Add(new TaskItem
        {
            Id = Guid.NewGuid(), OwnerId = TestDb.UserB, Title = "B的秘密任务",
            CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime
        });
        t.Db.SaveChanges();
    }

    [Fact]
    public async Task 搜索本人任务返回任务类型结果()
    {
        var (svc, t) = New();
        using var _t = t;
        Seed(t);
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "演示", default));
        Assert.Equal("RESULTS", p.Json.GetProperty("kind").GetString());
        var items = p.Json.GetProperty("items");
        Assert.Contains(items.EnumerateArray(), i => i.GetProperty("type").GetString() == "task" && i.GetProperty("title").GetString() == "准备课程演示");
    }

    [Fact]
    public async Task 搜索他人独有任务名无结果()
    {
        var (svc, t) = New();
        using var _t = t;
        Seed(t);
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "秘密任务", default));
        Assert.Equal(0, p.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 搜索返回项目分组与标签类型()
    {
        var (svc, t) = New();
        using var _t = t;
        Seed(t);
        var project = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "课程设计", default));
        Assert.Contains(project.Json.GetProperty("items").EnumerateArray(), i => i.GetProperty("type").GetString() == "project");
        var tag = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "课程", default));
        Assert.Contains(tag.Json.GetProperty("items").EnumerateArray(), i => i.GetProperty("type").GetString() == "tag");
    }

    [Fact]
    public async Task 快捷词明天返回upcoming与次日日期()
    {
        var (svc, t) = New();
        using var _t = t;
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "明天", default));
        Assert.Equal("SHORTCUT", p.Json.GetProperty("kind").GetString());
        Assert.Equal("upcoming", p.Json.GetProperty("targetView").GetString());
        Assert.Equal("2026-12-21", p.Json.GetProperty("anchorDate").GetString());
    }

    [Fact]
    public async Task 快捷词截止日期返回deadlines()
    {
        var (svc, t) = New();
        using var _t = t;
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "截止日期", default));
        Assert.Equal("SHORTCUT", p.Json.GetProperty("kind").GetString());
        Assert.Equal("deadlines", p.Json.GetProperty("targetView").GetString());
    }

    [Fact]
    public async Task 快捷词重复返回启用中的重复任务()
    {
        var (svc, t) = New();
        using var _t = t;
        var rule = new RecurrenceRule { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, SourceTaskId = Guid.NewGuid(),
            Frequency = "WEEKLY", IntervalCount = 1, StartDate = new DateOnly(2026, 12, 1), Active = true };
        t.Db.Rules.Add(rule);
        t.Db.Tasks.Add(new TaskItem { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "每周复盘", RuleId = rule.Id,
            CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime });
        t.Db.SaveChanges();

        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "重复", default));
        Assert.Equal("SHORTCUT", p.Json.GetProperty("kind").GetString());
        Assert.Equal("recurring", p.Json.GetProperty("targetView").GetString());
        Assert.Contains(p.Json.GetProperty("items").EnumerateArray(), i => i.GetProperty("title").GetString() == "每周复盘");
    }

    [Fact]
    public async Task 已删除任务不出现在搜索结果()
    {
        var (svc, t) = New();
        using var _t = t;
        t.Db.Tasks.Add(new TaskItem { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "已删除的任务",
            DeletedAt = T0.UtcDateTime, CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime });
        t.Db.SaveChanges();
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "已删除", default));
        Assert.Equal(0, p.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 空关键字返回空结果()
    {
        var (svc, t) = New();
        using var _t = t;
        var p = await ResultProbe.ExecuteAsync(await svc.SearchAsync(Actor(TestDb.UserA), "  ", default));
        Assert.Equal("RESULTS", p.Json.GetProperty("kind").GetString());
        Assert.Equal(0, p.Json.GetProperty("items").GetArrayLength());
    }
}
