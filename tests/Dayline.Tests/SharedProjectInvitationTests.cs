using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

/// <summary>共享项目与成员邀请（UC31–UC33；AT-UC31、AT-UC32、AT-UC33）。</summary>
public class SharedProjectServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 4, 0, 0, TimeSpan.Zero);
    private static ActorContext Actor(Guid id) => new() { UserId = id, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static (SharedProjectService Svc, TestDb T, FakeClock Clock) New()
    {
        var t = new TestDb();
        var clock = new FakeClock(T0);
        return (new SharedProjectService(t.Db, clock), t, clock);
    }

    private static void SeedUsers(TestDb t, params Guid[] ids)
    {
        foreach (var id in ids)
            t.Db.AppUsers.Add(new AppUser { Id = id, LoginName = "u" + id.ToString("N")[..8], DisplayName = "用户" + id.ToString("N")[..4], TimeZone = "Asia/Shanghai", CreatedAt = T0.UtcDateTime, Version = 1 });
        t.Db.SaveChanges();
    }

    private static async Task<Guid> CreateProject(SharedProjectService svc, Guid actor)
    {
        var p = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(actor), new CreateSharedProjectRequest("课程设计"), null, default));
        Assert.Equal(201, p.Status);
        return Guid.Parse(p.Json.GetProperty("id").GetString()!);
    }

    [Fact]
    public async Task 拒绝邀请仅受邀人可操作且不能再接受()
    {
        var (svc, t, _) = New();
        using var db = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var project = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), project, new InviteMemberRequest(TestDb.UserB), default);
        var id = t.Db.Invitations.Single().Id;
        async Task<int> Decline(Guid user) =>
            (await ResultProbe.ExecuteAsync(await svc.DeclineAsync(Actor(user), id, default))).Status;
        Assert.Equal(404, await Decline(TestDb.UserA));
        Assert.Equal(204, await Decline(TestDb.UserB));
        Assert.Equal(204, await Decline(TestDb.UserB));
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(await svc.AcceptAsync(Actor(TestDb.UserB), id, default))).Status);
        Assert.False(t.Db.Memberships.Any(m => m.UserId == TestDb.UserB));
    }

    // ---------- AT-UC31 ----------

    [Fact]
    public async Task 创建共享项目同时成为发起者并获得成员权限()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA);
        var p = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest(" 课程设计 "), null, default));
        Assert.Equal(201, p.Status);
        Assert.Equal("课程设计", p.Json.GetProperty("title").GetString());
        Assert.Equal("INITIATOR", p.Json.GetProperty("role").GetString());

        var projectId = Guid.Parse(p.Json.GetProperty("id").GetString()!);
        var m = await t.Db.Memberships.SingleAsync(x => x.ProjectId == projectId);
        Assert.Equal(TestDb.UserA, m.UserId);
        Assert.Equal("INITIATOR", m.Role);
        Assert.True(m.Active);
    }

    [Fact]
    public async Task 标题为空或超长返回422()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest("   "), null, default))).Status);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest(new string('x', 201)), null, default))).Status);
    }

    [Fact]
    public async Task 未获成员资格的账号无法打开项目或查看成员()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);

        // 未加入者：列表为空、成员列表 404
        var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserB), default));
        Assert.Equal(0, list.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.MembersAsync(Actor(TestDb.UserB), projectId, default))).Status);
    }

    [Fact]
    public async Task 列表只返回当前账号的有效成员项目及自身角色()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();
        await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default);

        var aList = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserA), default));
        var bList = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserB), default));
        Assert.Equal("INITIATOR", aList.Json.GetProperty("items")[0].GetProperty("role").GetString());
        Assert.Equal("PARTICIPANT", bList.Json.GetProperty("items")[0].GetProperty("role").GetString());
    }

    [Fact]
    public async Task 相同幂等键只创建一个共享项目()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA);
        var key = Guid.NewGuid().ToString();
        var r1 = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest("课程设计"), key, default));
        var r2 = await ResultProbe.ExecuteAsync(await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest("课程设计"), key, default));
        Assert.Equal(201, r1.Status);
        Assert.Equal(201, r2.Status);
        Assert.Equal(r1.Json.GetProperty("id").GetString(), r2.Json.GetProperty("id").GetString());
        Assert.Equal(1, await t.Db.SharedProjects.CountAsync());
        Assert.Equal(1, await t.Db.Memberships.CountAsync());
    }

    [Fact]
    public async Task 相同幂等键不同标题返回409()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA);
        var key = Guid.NewGuid().ToString();
        await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest("课程设计"), key, default);
        var conflict = await svc.CreateAsync(Actor(TestDb.UserA), new CreateSharedProjectRequest("别的项目"), key, default);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(conflict)).Status);
    }

    // ---------- AT-UC32 ----------

    [Fact]
    public async Task 发起者与参与者都可发起有效邀请()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB, TestDb.UserC, TestDb.UserD);
        var projectId = await CreateProject(svc, TestDb.UserA);
        // 先让 B 成为参与者
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        await svc.AcceptAsync(Actor(TestDb.UserB), t.Db.Invitations.Single(i => i.InviteeId == TestDb.UserB).Id, default);

        // 参与者 B 邀请 C；发起者 A 邀请 D
        var byParticipant = await ResultProbe.ExecuteAsync(await svc.InviteAsync(Actor(TestDb.UserB), projectId, new InviteMemberRequest(TestDb.UserC), default));
        var byInitiator = await ResultProbe.ExecuteAsync(await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserD), default));
        Assert.Equal(201, byParticipant.Status);
        Assert.Equal(201, byInitiator.Status);
        Assert.Equal(2, await t.Db.Invitations.CountAsync(i => i.Status == InvitationStatus.PENDING));
    }

    [Fact]
    public async Task 非成员不能发起邀请()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB, TestDb.UserC);
        var projectId = await CreateProject(svc, TestDb.UserA);
        var res = await svc.InviteAsync(Actor(TestDb.UserC), projectId, new InviteMemberRequest(TestDb.UserB), default);
        Assert.Equal(403, (await ResultProbe.ExecuteAsync(res)).Status);
    }

    [Fact]
    public async Task 目标账号不存在返回422()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA);
        var projectId = await CreateProject(svc, TestDb.UserA);
        var res = await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(Guid.NewGuid()), default);
        Assert.Equal(422, (await ResultProbe.ExecuteAsync(res)).Status);
    }

    [Fact]
    public async Task 已是成员或已有待接受邀请返回409()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);

        var first = await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(first)).Status);
        var second = await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        Assert.Equal(409, (await ResultProbe.ExecuteAsync(second)).Status);

        // B 接受后成为成员，再邀请 → 409 ALREADY_MEMBER
        var inv = t.Db.Invitations.Single();
        await svc.AcceptAsync(Actor(TestDb.UserB), inv.Id, default);
        var third = await ResultProbe.ExecuteAsync(await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default));
        Assert.Equal(409, third.Status);
        Assert.Equal("ALREADY_MEMBER", third.Json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task 受邀人在接受前无法查看项目日程或成员()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);

        // 受邀人 B 尚未接受：列表看不到项目、成员 404
        var list = await ResultProbe.ExecuteAsync(await svc.ListAsync(Actor(TestDb.UserB), default));
        Assert.Equal(0, list.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(await svc.MembersAsync(Actor(TestDb.UserB), projectId, default))).Status);
        // 但能在「我的邀请」里看到
        var mine = await ResultProbe.ExecuteAsync(await svc.MyInvitationsAsync(Actor(TestDb.UserB), default));
        Assert.Equal(1, mine.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 我的邀请只返回本人的未过期待接受邀请()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB, TestDb.UserC);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);

        var bMine = await ResultProbe.ExecuteAsync(await svc.MyInvitationsAsync(Actor(TestDb.UserB), default));
        var cMine = await ResultProbe.ExecuteAsync(await svc.MyInvitationsAsync(Actor(TestDb.UserC), default));
        Assert.Equal(1, bMine.Json.GetProperty("items").GetArrayLength());
        Assert.Equal("课程设计", bMine.Json.GetProperty("items")[0].GetProperty("projectTitle").GetString());
        Assert.Equal(0, cMine.Json.GetProperty("items").GetArrayLength());
    }

    // ---------- AT-UC33 ----------

    [Fact]
    public async Task 指定用户接受后成为参与者并可发出新邀请()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB, TestDb.UserC);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();

        var accepted = await ResultProbe.ExecuteAsync(await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default));
        Assert.Equal(200, accepted.Status);
        Assert.Equal("PARTICIPANT", accepted.Json.GetProperty("role").GetString());
        Assert.Equal(TestDb.UserB, accepted.Json.GetProperty("userId").GetGuid());

        var m = await t.Db.Memberships.SingleAsync(x => x.ProjectId == projectId && x.UserId == TestDb.UserB);
        Assert.True(m.Active);

        // 接受后可发出新邀请
        var inv = await svc.InviteAsync(Actor(TestDb.UserB), projectId, new InviteMemberRequest(TestDb.UserC), default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(inv)).Status);
    }

    [Fact]
    public async Task 其他账号无法代为接受()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB, TestDb.UserC);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();

        var byOther = await svc.AcceptAsync(Actor(TestDb.UserC), invitation.Id, default);
        Assert.Equal(404, (await ResultProbe.ExecuteAsync(byOther)).Status);
        Assert.Equal(InvitationStatus.PENDING, t.Db.Invitations.Single().Status);
    }

    [Fact]
    public async Task 重复接受不产生第二条成员关系()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();

        var first = await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default);
        var second = await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(first)).Status);
        Assert.Equal(200, (await ResultProbe.ExecuteAsync(second)).Status);
        Assert.Equal(1, await t.Db.Memberships.CountAsync(m => m.ProjectId == projectId && m.UserId == TestDb.UserB));
    }

    [Fact]
    public async Task 已过期邀请返回409且不建立成员关系()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();

        clock.Advance(TimeSpan.FromDays(8));
        var res = await ResultProbe.ExecuteAsync(await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default));
        Assert.Equal(409, res.Status);
        Assert.Equal("INVITATION_EXPIRED", res.Json.GetProperty("code").GetString());
        Assert.Equal(InvitationStatus.EXPIRED, t.Db.Invitations.Single().Status);
        Assert.False(await t.Db.Memberships.AnyAsync(m => m.ProjectId == projectId && m.UserId == TestDb.UserB));
    }

    [Fact]
    public async Task 邀请状态已终结时接受返回409()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var invitation = t.Db.Invitations.Single();
        invitation.Status = InvitationStatus.REVOKED;
        t.Db.SaveChanges();

        Assert.Equal(409, (await ResultProbe.ExecuteAsync(await svc.AcceptAsync(Actor(TestDb.UserB), invitation.Id, default))).Status);
        Assert.False(await t.Db.Memberships.AnyAsync(m => m.ProjectId == projectId && m.UserId == TestDb.UserB));
    }

    [Fact]
    public async Task 接受后可以查看全体成员日程()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);

        // A 发布一条全体成员日程
        var scheduleSvc = new SharedScheduleService(t.Db, new FakeClock(T0));
        var pub = await scheduleSvc.PublishAsync(Actor(TestDb.UserA), projectId,
            new PublishSharedScheduleRequest("全体评审", T0.AddHours(1), T0.AddHours(2), "ALL_MEMBERS", null), null, default);
        Assert.Equal(201, (await ResultProbe.ExecuteAsync(pub)).Status);

        // B 接受前看不到
        var before = await ResultProbe.ExecuteAsync(await scheduleSvc.ListAsync(Actor(TestDb.UserB), projectId, default));
        Assert.Equal(404, before.Status);

        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        await svc.AcceptAsync(Actor(TestDb.UserB), t.Db.Invitations.Single().Id, default);
        var after = await ResultProbe.ExecuteAsync(await scheduleSvc.ListAsync(Actor(TestDb.UserB), projectId, default));
        Assert.Equal(1, after.Json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 已过期邀请后可重新邀请()
    {
        var (svc, t, clock) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default);
        var old = t.Db.Invitations.Single();

        clock.Advance(TimeSpan.FromDays(8));
        var again = await ResultProbe.ExecuteAsync(await svc.InviteAsync(Actor(TestDb.UserA), projectId, new InviteMemberRequest(TestDb.UserB), default));
        Assert.Equal(201, again.Status);
        var all = await t.Db.Invitations.Where(i => i.ProjectId == projectId && i.InviteeId == TestDb.UserB).ToListAsync();
        Assert.Equal(2, all.Count);
        Assert.Single(all, i => i.Status == InvitationStatus.PENDING);
        Assert.Contains(all, i => i.Id == old.Id && i.Status == InvitationStatus.EXPIRED);
    }

    [Fact]
    public async Task 成员列表返回有效成员及显示名()
    {
        var (svc, t, _) = New();
        using var _t = t;
        SeedUsers(t, TestDb.UserA, TestDb.UserB);
        var projectId = await CreateProject(svc, TestDb.UserA);
        var members = await ResultProbe.ExecuteAsync(await svc.MembersAsync(Actor(TestDb.UserA), projectId, default));
        Assert.Equal(1, members.Json.GetProperty("items").GetArrayLength());
        Assert.Equal("INITIATOR", members.Json.GetProperty("items")[0].GetProperty("role").GetString());
        Assert.False(string.IsNullOrEmpty(members.Json.GetProperty("items")[0].GetProperty("displayName").GetString()));
    }
}
