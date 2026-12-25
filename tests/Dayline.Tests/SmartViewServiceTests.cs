using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Xunit;

namespace Dayline.Tests;

/// <summary>七大智能视图（UC25、UC26、UC30；设计 §7.2）。</summary>
public class SmartViewServiceTests
{
    // 2026-12-20 12:00 Asia/Shanghai = 04:00Z → 本地 today = 2026-12-20
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (SmartViewService Svc, TestDb T) New()
    {
        var t = new TestDb();
        return (new SmartViewService(t.Db, new FakeClock(T0)), t);
    }

    private static TaskItem Task(TestDb t, Guid owner, string title, DateOnly? planned = null, DateOnly? due = null,
        bool someday = false, DateTime? completed = null, Guid? projectId = null)
    {
        var item = new TaskItem
        {
            Id = Guid.NewGuid(), OwnerId = owner, Title = title, PlannedDate = planned, DueDate = due,
            IsSomeday = someday, CompletedAt = completed, ProjectId = projectId,
            CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime
        };
        t.Db.Tasks.Add(item);
        t.Db.SaveChanges();
        return item;
    }

    private static PersonalSchedule Schedule(TestDb t, Guid owner, string title, DateTime startUtc, DateTime endUtc)
    {
        var s = new PersonalSchedule
        {
            Id = Guid.NewGuid(), OwnerId = owner, Title = title, StartAt = startUtc, EndAt = endUtc,
            CreatedAt = T0.UtcDateTime, UpdatedAt = T0.UtcDateTime, Version = 1
        };
        t.Db.PersonalSchedules.Add(s);
        t.Db.SaveChanges();
        return s;
    }

    private static async Task<Dayline.Tests.ResultProbe.Probe> View(SmartViewService svc, string name, int expected = 200)
    {
        var p = await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserA), name, null, null, default));
        Assert.Equal(expected, p.Status);
        return p;
    }

    [Fact]
    public async Task today包含当天计划或截止的未完成任务与当天日程()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "今天计划", planned: today);
        Task(t, TestDb.UserA, "今天截止", due: today);
        Task(t, TestDb.UserA, "明天", planned: today.AddDays(1));
        Task(t, TestDb.UserA, "已完成", planned: today, completed: T0.UtcDateTime);
        Task(t, TestDb.UserB, "他人今天", planned: today);
        // 本地 10:00-11:00 = UTC 02:00-03:00
        Schedule(t, TestDb.UserA, "今天会议", T0.UtcDateTime.AddHours(-2), T0.UtcDateTime.AddHours(-1));

        var p = await View(svc, "today");
        Assert.Equal("2026-12-20", p.Json.GetProperty("date").GetString());
        var titles = p.Json.GetProperty("tasks").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToList();
        Assert.Contains("今天计划", titles);
        Assert.Contains("今天截止", titles);
        Assert.DoesNotContain("明天", titles);
        Assert.DoesNotContain("已完成", titles);
        Assert.DoesNotContain("他人今天", titles);
        Assert.Equal(1, p.Json.GetProperty("schedules").GetArrayLength());
    }

    [Fact]
    public async Task today角标overdueDueSoonInbox()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "逾期1", due: today.AddDays(-1));
        Task(t, TestDb.UserA, "临期1", due: today.AddDays(1));
        Task(t, TestDb.UserA, "临期2", due: today.AddDays(3));
        Task(t, TestDb.UserA, "远处", due: today.AddDays(10));
        Task(t, TestDb.UserA, "收件箱", projectId: null); // planned null, 非 someday → inbox

        var p = await View(svc, "today");
        Assert.Equal(1, p.Json.GetProperty("overdueCount").GetInt32());
        Assert.Equal(2, p.Json.GetProperty("dueSoonCount").GetInt32());
        Assert.True(p.Json.GetProperty("inboxCount").GetInt32() >= 1);
    }

    [Fact]
    public async Task upcoming按未来日期分桶()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "明天任务", planned: today.AddDays(1));
        Task(t, TestDb.UserA, "五天后", due: today.AddDays(5));
        Task(t, TestDb.UserA, "太远", planned: today.AddDays(20));

        var p = await View(svc, "upcoming");
        var buckets = p.Json.GetProperty("buckets").EnumerateArray().ToList();
        Assert.Equal("2026-12-21", buckets[0].GetProperty("date").GetString());
        var all = buckets.SelectMany(b => b.GetProperty("items").EnumerateArray()).Select(x => x.GetProperty("title").GetString()).ToList();
        Assert.Contains("明天任务", all);
        Assert.Contains("五天后", all);
        Assert.DoesNotContain("太远", all);
    }

    [Fact]
    public async Task deadlines只含有截止日期的未完成任务并标注逾期()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "逾期", due: today.AddDays(-2));
        Task(t, TestDb.UserA, "无截止", planned: today);
        Task(t, TestDb.UserA, "已完成", due: today, completed: T0.UtcDateTime);

        var p = await View(svc, "deadlines");
        var items = p.Json.GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal("逾期", items[0].GetProperty("title").GetString());
        Assert.Equal(2, items[0].GetProperty("overdueDays").GetInt32());
    }

    [Fact]
    public async Task inbox只返回无项目无排期未完成的收件箱任务()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "收件箱1");
        Task(t, TestDb.UserA, "已排期", planned: today);
        Task(t, TestDb.UserA, "某天", someday: true);

        var p = await View(svc, "inbox");
        var titles = p.Json.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToList();
        Assert.Contains("收件箱1", titles);
        Assert.DoesNotContain("已排期", titles);
        Assert.DoesNotContain("某天", titles);
        Assert.Equal(1, p.Json.GetProperty("inboxCount").GetInt32());
    }

    [Fact]
    public async Task someday与anytime的区分()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        Task(t, TestDb.UserA, "某天任务", someday: true);
        Task(t, TestDb.UserA, "随时任务", planned: today.AddDays(5));
        Task(t, TestDb.UserA, "收件箱任务");           // 无项目、无排期 → 不进 anytime
        Task(t, TestDb.UserA, "已完成", completed: T0.UtcDateTime);

        var someday = await View(svc, "someday");
        Assert.Equal(1, someday.Json.GetProperty("items").GetArrayLength());
        Assert.Equal("某天任务", someday.Json.GetProperty("items")[0].GetProperty("title").GetString());

        var anytime = await View(svc, "anytime");
        var titles = anytime.Json.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToList();
        Assert.Contains("随时任务", titles);
        Assert.DoesNotContain("某天任务", titles);
        Assert.DoesNotContain("收件箱任务", titles);
    }

    [Fact]
    public async Task anytime含活跃项目任务但不含已归档项目任务()
    {
        var (svc, t) = New();
        using var _t = t;
        var active = new PersonalProject { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "活跃" };
        var archived = new PersonalProject { Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "归档", Status = "ARCHIVED", ClosedAt = T0.UtcDateTime };
        t.Db.PersonalProjects.AddRange(active, archived);
        t.Db.SaveChanges();
        Task(t, TestDb.UserA, "活跃项目任务", projectId: active.Id);
        Task(t, TestDb.UserA, "归档项目任务", projectId: archived.Id);

        var p = await View(svc, "anytime");
        var titles = p.Json.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("title").GetString()).ToList();
        Assert.Contains("活跃项目任务", titles);
        Assert.DoesNotContain("归档项目任务", titles);
    }

    [Fact]
    public async Task upcoming含启用中重复规则的下一期预览()
    {
        var (svc, t) = New();
        using var _t = t;
        var today = new DateOnly(2026, 12, 20);
        var source = Task(t, TestDb.UserA, "每周复盘", planned: today.AddDays(-3));
        var rule = new RecurrenceRule
        {
            Id = Guid.NewGuid(), OwnerId = TestDb.UserA, SourceTaskId = source.Id,
            Frequency = "WEEKLY", IntervalCount = 1, StartDate = today.AddDays(-3),
            NextCycleDate = today.AddDays(4), Active = true
        };
        t.Db.Rules.Add(rule);
        source.RuleId = rule.Id;
        t.Db.SaveChanges();

        var p = await View(svc, "upcoming");
        var items = p.Json.GetProperty("buckets").EnumerateArray()
            .SelectMany(b => b.GetProperty("items").EnumerateArray()).ToList();
        Assert.Contains(items, i => i.GetProperty("type").GetString() == "recurrence-preview"
            && i.GetProperty("title").GetString() == "每周复盘");
    }

    [Fact]
    public async Task logbook合并已完成任务与已完成归档项目()
    {
        var (svc, t) = New();
        using var _t = t;
        Task(t, TestDb.UserA, "已完成任务", completed: T0.UtcDateTime);
        t.Db.PersonalProjects.Add(new PersonalProject
        {
            Id = Guid.NewGuid(), OwnerId = TestDb.UserA, Title = "已完成项目", Status = "COMPLETED", ClosedAt = T0.UtcDateTime
        });
        t.Db.SaveChanges();

        var p = await View(svc, "logbook");
        var items = p.Json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Contains(items, i => i.GetProperty("type").GetString() == "task" && i.GetProperty("title").GetString() == "已完成任务");
        Assert.Contains(items, i => i.GetProperty("type").GetString() == "project" && i.GetProperty("title").GetString() == "已完成项目");
    }

    [Fact]
    public async Task 未知视图名返回404()
    {
        var (svc, t) = New();
        using var _t = t;
        var p = await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserA), "nope", null, null, default));
        Assert.Equal(404, p.Status);
    }

    [Fact]
    public async Task 非法时区返回422()
    {
        var (svc, t) = New();
        using var _t = t;
        var p = await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserA), "today", "Bad/Zone", null, default));
        Assert.Equal(422, p.Status);
    }
}
