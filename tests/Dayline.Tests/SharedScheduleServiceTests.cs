using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>共享日程（UC34–UC39；AT-UC34~39、AT-NFR01-03）。</summary>
public class SharedScheduleServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (SharedScheduleService Svc, TestDb T) New()
    {
        var t = new TestDb();
        return (new SharedScheduleService(t.Db, new FakeClock(T0)), t);
    }

    private static PublishSharedScheduleRequest AllMembers(string title = "全体日程")
        => new(title, T0.AddHours(1), T0.AddHours(2), "ALL_MEMBERS", null);

    private static PublishSharedScheduleRequest Targeted(params Guid[] ids)
        => new("定向日程", T0.AddHours(1), T0.AddHours(2), "TARGETED_MEMBERS", ids);

    [Fact]
    public async Task MultipleMembersShareVersionAndCompletionTime()
    {
        var (svc, t) = New();
        using var fixture = t;
        var a = Actor(TestDb.UserA);
        var b = Actor(TestDb.UserB);
        t.SeedSharedProject(a.UserId, b.UserId);
        var created = await ResultProbe.ExecuteAsync(await svc.PublishAsync(a, t.ProjectId, AllMembers(), null, default));
        var id = created.Json.GetProperty("id").GetGuid();
        Assert.Equal("\"1\"", created.ETag);
        var edited = await ResultProbe.ExecuteAsync(await svc.PatchAsync(b, id, new() { Title = "调整" }, created.ETag, default));
        Assert.Equal("\"2\"", edited.ETag);
        var done = await ResultProbe.ExecuteAsync(await svc.CompleteAsync(a, id, edited.ETag, default));
        var replay = await ResultProbe.ExecuteAsync(await svc.CompleteAsync(b, id, edited.ETag, default));
        Assert.Equal("\"3\"", done.ETag);
        Assert.Equal(done.Body, replay.Body);
        var cancelled = await ResultProbe.ExecuteAsync(await svc.CancelAsync(b, id, done.ETag, default));
        Assert.Equal("\"4\"", cancelled.ETag);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(await svc.CompleteAsync(a, id, done.ETag, default))).Status);
    }

    [Fact]
    public async Task 发起者与参与者各发一条_全体成员都能看到两条()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB, TestDb.UserC);

        Assert.Equal(201, (await ResultProbe.ExecuteAsync(
            await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, AllMembers("A发布"), null, default))).Status);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(
            await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, AllMembers("B发布"), null, default))).Status);

        foreach (var who in new[] { TestDb.UserA, TestDb.UserB, TestDb.UserC })
        {
            var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(who), t.ProjectId, default));
            Assert.Equal(2, list.Json.GetProperty("items").GetArrayLength());
        }
    }

    [Fact]
    public async Task 非成员发布被拒绝()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA);
        var res = await svc.PublishAsync(Actor(TestDb.UserD), t.ProjectId, AllMembers(), null, default);
        Assert.Equal(403, (await ResultProbe.ExecuteAsync(res)).Status);
    }

    [Fact]
    public async Task 定向日程仅发布者与接收人可见_未被选中的发起者也不可见()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB, TestDb.UserC, TestDb.UserD);
        // B 向 C 定向发布；A 是未被选中的成员
        var pub = await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserC), null, default);
        var id = Guid.Parse((await ResultProbe.ExecuteAsync(pub)).Json.GetProperty("id").GetString()!);

        // B（发布者）与 C（接收人）可见
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserB), id, default))).Status);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserC), id, default))).Status);
        // A、D 不可见（404）
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserA), id, default))).Status);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserD), id, default))).Status);

        // 列表同样过滤
        var aList = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), t.ProjectId, default));
        Assert.Equal(0, aList.Json.GetProperty("items").GetArrayLength());
        var cList = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserC), t.ProjectId, default));
        Assert.Equal(1, cList.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 定向发布空名单或非成员名单返回422()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB);
        var empty = await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, Targeted(), null, default);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(empty)).Status);

        var outsider = await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, Targeted(TestDb.UserD), null, default);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(outsider)).Status);
    }

    [Fact]
    public async Task 全体发布带接收名单返回422()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB);
        var bad = new PublishSharedScheduleRequest("x", T0.AddHours(1), T0.AddHours(2), "ALL_MEMBERS", new[] { TestDb.UserB });
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, bad, null, default))).Status);
    }

    [Fact]
    public async Task 相同幂等键同摘要只产生一条日程_异摘要返回409()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB, TestDb.UserC);
        var key = Guid.NewGuid().ToString();

        var first = await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserC), key, default);
        var second = await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserC), key, default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(first)).Status);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(second)).Status);
        Assert.Equal(1, await t.Db.SharedSchedules.CountAsync());
        Assert.Equal(1, await t.Db.RequestReceipts.CountAsync());

        var different = await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserB), key, default);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(different)).Status);
    }

    [Fact]
    public async Task 参与者可修改发起者发布的全体日程_版本冲突返回412()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB);
        await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, AllMembers(), null, default);
        var id = t.Db.SharedSchedules.Single().Id;

        var ok = await svc.PatchAsync(Actor(TestDb.UserB), id, new PatchSharedScheduleRequest { Title = "改标题" }, "\"1\"", default);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(ok)).Status);

        var stale = await svc.PatchAsync(Actor(TestDb.UserA), id, new PatchSharedScheduleRequest { Title = "旧版本" }, "\"1\"", default);
        Assert.Equal(412, (await ResultProbe.ExecuteAsync(stale)).Status);
    }

    [Fact]
    public async Task 定向日程范围外成员的修改与完成被拒绝()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB, TestDb.UserC, TestDb.UserD);
        await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserC), null, default);
        var id = t.Db.SharedSchedules.Single().Id;

        var patch = await svc.PatchAsync(Actor(TestDb.UserA), id, new PatchSharedScheduleRequest { Title = "越权" }, "\"1\"", default);
        var complete = await svc.CompleteAsync(Actor(TestDb.UserD), id, "\"1\"", default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(patch)).Status);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(complete)).Status);
    }

    [Fact]
    public async Task 取消后退出有效列表且不能再完成()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB);
        await svc.PublishAsync(Actor(TestDb.UserA), t.ProjectId, AllMembers(), null, default);
        var id = t.Db.SharedSchedules.Single().Id;

        var cancel = await svc.CancelAsync(Actor(TestDb.UserB), id, "\"1\"", default);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(cancel)).Status);

        var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), t.ProjectId, default));
        Assert.Equal(0, list.Json.GetProperty("items").GetArrayLength());

        var complete = await svc.CompleteAsync(Actor(TestDb.UserA), id, "\"2\"", default);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(complete)).Status);
    }

    [Fact]
    public async Task 成员资格失效后即使接收关系仍在也不可见()
    {
        var (svc, t) = New();
        using var _t = t;
        t.SeedSharedProject(TestDb.UserA, TestDb.UserB, TestDb.UserC);
        await svc.PublishAsync(Actor(TestDb.UserB), t.ProjectId, Targeted(TestDb.UserC), null, default);
        var id = t.Db.SharedSchedules.Single().Id;

        var m = await t.Db.Memberships.FirstAsync(x => x.ProjectId == t.ProjectId && x.UserId == TestDb.UserC);
        m.Active = false;
        await t.Db.SaveChangesAsync();

        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.GetAsync(Actor(TestDb.UserC), id, default))).Status);
    }
}
