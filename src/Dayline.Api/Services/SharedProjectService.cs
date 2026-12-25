using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

/// <summary>
/// 共享项目与成员邀请构件（设计 §8；UC31–UC33）。
/// - 创建共享项目：同一事务写入 SharedProject + Membership(INITIATOR) + RequestReceipt（幂等）
/// - 邀请：发起者与参与者同权；未接受前受邀人无任何项目访问权
/// - 接受：仅受邀本人；重复接受幂等复用成员关系
/// </summary>
public sealed class SharedProjectService(DaylineDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    public const int InvitationValidDays = 7;

    private Task<bool> IsActiveMember(Guid projectId, Guid userId, CancellationToken ct)
        => db.Memberships.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId && m.Active, ct);

    /// <summary>UC31：创建共享项目（幂等：Idempotency-Key + PayloadHash + RequestReceipt）。</summary>
    public async Task<IResult> CreateAsync(ActorContext actor, CreateSharedProjectRequest req,
        string? idempotencyKey, CancellationToken ct)
    {
        var title = (req.Title ?? string.Empty).Trim();
        if (title.Length == 0) return ApiErrors.Validation("标题不能为空。", "title");
        if (title.Length > 200) return ApiErrors.Validation("标题不能超过 200 字符。", "title");

        var hash = PayloadHash.ComputeProject(title);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var receipt = await db.RequestReceipts.FirstOrDefaultAsync(
                r => r.UserId == actor.UserId && r.Operation == "SharedProject.Create"
                     && r.RequestKey == idempotencyKey, ct);
            if (receipt is not null)
            {
                if (receipt.PayloadHash != hash)
                    return ApiErrors.Conflict("相同 Idempotency-Key 的请求内容不一致。", "IDEMPOTENCY_MISMATCH");
                var existing = await db.SharedProjects.FirstOrDefaultAsync(p => p.Id == receipt.ResourceId, ct);
                if (existing is not null)
                {
                    var role = await db.Memberships.Where(m => m.ProjectId == existing.Id && m.UserId == actor.UserId)
                        .Select(m => m.Role).FirstOrDefaultAsync(ct) ?? "INITIATOR";
                    return Results.Json(ToDto(existing, role), statusCode: 201);
                }
            }
        }

        var now = Now;
        var project = new SharedProject { Id = Guid.NewGuid(), Title = title, CreatedAt = now, Version = 1 };
        var membership = new Membership
        {
            ProjectId = project.Id, UserId = actor.UserId, Role = "INITIATOR", JoinedAt = now, Active = true, Version = 1
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SharedProjects.Add(project);
        db.Memberships.Add(membership);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            db.RequestReceipts.Add(new RequestReceipt
            {
                UserId = actor.UserId, Operation = "SharedProject.Create", RequestKey = idempotencyKey!,
                PayloadHash = hash, ResourceId = project.Id, CreatedAt = now
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Results.Json(ToDto(project, "INITIATOR"), statusCode: 201);
    }

    /// <summary>GET /shared-projects：仅返回当前账号 active=1 的共享项目及自身 role。</summary>
    public async Task<IResult> ListAsync(ActorContext actor, CancellationToken ct)
    {
        var items = await (
            from p in db.SharedProjects
            join m in db.Memberships on p.Id equals m.ProjectId
            where m.UserId == actor.UserId && m.Active
            orderby p.CreatedAt, p.Id
            select new SharedProjectDto(p.Id, p.Title, m.Role, p.CreatedAt, p.Version)
        ).ToListAsync(ct);
        return Results.Json(new { items, nextCursor = (string?)null });
    }

    /// <summary>GET /shared-projects/{p}/members：有效成员返回 active=1 成员列表。</summary>
    public async Task<IResult> MembersAsync(ActorContext actor, Guid projectId, CancellationToken ct)
    {
        if (!await IsActiveMember(projectId, actor.UserId, ct)) return ApiErrors.NotFound();
        var items = await (
            from m in db.Memberships
            join u in db.AppUsers on m.UserId equals u.Id
            where m.ProjectId == projectId && m.Active
            orderby m.JoinedAt, m.UserId
            select new SharedProjectMemberDto(m.UserId, u.DisplayName, m.Role, m.JoinedAt)
        ).ToListAsync(ct);
        return Results.Json(new { items, nextCursor = (string?)null });
    }

    /// <summary>UC32：邀请成员。发起者与参与者同权；目标不存在 422；已是成员或已有未过期 PENDING 邀请 409。</summary>
    public async Task<IResult> InviteAsync(ActorContext actor, Guid projectId, InviteMemberRequest req, CancellationToken ct)
    {
        if (!await IsActiveMember(projectId, actor.UserId, ct))
            return ApiErrors.Forbidden("非项目有效成员，不能发起邀请。");

        Guid inviteeId;
        if (req.InviteeId is { } id) inviteeId = id;
        else if (!string.IsNullOrWhiteSpace(req.InviteeLoginName))
        {
            var name = AccountService.Normalize(req.InviteeLoginName);
            var user = name is null ? null : await db.AppUsers.FirstOrDefaultAsync(u => u.LoginName == name, ct);
            if (user is null) return ApiErrors.Validation("目标账号不存在。", "inviteeId");
            inviteeId = user.Id;
        }
        else return ApiErrors.Validation("inviteeId 必填。", "inviteeId");

        if (!await db.AppUsers.AnyAsync(u => u.Id == inviteeId, ct))
            return ApiErrors.Validation("目标账号不存在。", "inviteeId");

        if (await IsActiveMember(projectId, inviteeId, ct))
            return ApiErrors.Conflict("该账号已是项目成员。", "ALREADY_MEMBER");

        var now = Now;
        var existing = await db.Invitations
            .Where(i => i.ProjectId == projectId && i.InviteeId == inviteeId && i.Status == InvitationStatus.PENDING)
            .ToListAsync(ct);
        // 顺手把已超时的 PENDING 邀请置为 EXPIRED（设计 §8.3）
        var expired = existing.Where(i => i.ExpiresAt <= now).ToList();
        foreach (var old in expired)
        {
            old.Status = InvitationStatus.EXPIRED;
            old.Version++;
        }
        if (existing.Any(i => i.ExpiresAt > now))
        {
            if (expired.Count > 0) await db.SaveChangesAsync(ct);
            return ApiErrors.Conflict("该账号已有未过期的待接受邀请。", "INVITATION_ALREADY_PENDING");
        }
        // 先保存过期状态，再插入新的 PENDING，避免过滤唯一索引 UQ_Invitation_Pending 冲突
        if (expired.Count > 0) await db.SaveChangesAsync(ct);

        var invitation = new Invitation
        {
            Id = Guid.NewGuid(), ProjectId = projectId, InviterId = actor.UserId, InviteeId = inviteeId,
            Status = InvitationStatus.PENDING, CreatedAt = now, ExpiresAt = now.AddDays(InvitationValidDays), Version = 1
        };
        db.Invitations.Add(invitation);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return ApiErrors.Conflict("该账号已有未过期的待接受邀请。", "INVITATION_ALREADY_PENDING");
        }

        var projectTitle = await db.SharedProjects.Where(p => p.Id == projectId).Select(p => p.Title).FirstAsync(ct);
        var inviterName = await db.AppUsers.Where(u => u.Id == actor.UserId).Select(u => u.DisplayName).FirstAsync(ct);
        return Results.Json(ToDto(invitation, projectTitle, inviterName), statusCode: 201);
    }

    /// <summary>GET /me/invitations：仅 inviteeId == actorId 的未过期 PENDING 邀请。</summary>
    public async Task<IResult> MyInvitationsAsync(ActorContext actor, CancellationToken ct)
    {
        var now = Now;
        var items = await (
            from i in db.Invitations
            join p in db.SharedProjects on i.ProjectId equals p.Id
            join u in db.AppUsers on i.InviterId equals u.Id
            where i.InviteeId == actor.UserId && i.Status == InvitationStatus.PENDING && i.ExpiresAt > now
            orderby i.CreatedAt, i.Id
            select new InvitationDto(i.Id, i.ProjectId, p.Title, i.InviterId, u.DisplayName,
                i.InviteeId, i.Status.ToString(), i.CreatedAt, i.ExpiresAt, i.Version)
        ).ToListAsync(ct);
        return Results.Json(new { items, nextCursor = (string?)null });
    }

    /// <summary>
    /// UC33：接受邀请。仅受邀本人（他人 404）；PENDING 未过期 → ACCEPTED + 建/激活 PARTICIPANT 成员；
    /// 已过期 → EXPIRED + 409；ACCEPTED 幂等复用成员关系；其余终结状态 409。
    /// </summary>
    public async Task<IResult> AcceptAsync(ActorContext actor, Guid invitationId, CancellationToken ct)
    {
        var invitation = await db.Invitations.FirstOrDefaultAsync(i => i.Id == invitationId, ct);
        if (invitation is null || invitation.InviteeId != actor.UserId) return ApiErrors.NotFound();

        var now = Now;
        if (invitation.Status == InvitationStatus.ACCEPTED)
        {
            var existing = await db.Memberships.FirstOrDefaultAsync(
                m => m.ProjectId == invitation.ProjectId && m.UserId == actor.UserId, ct);
            if (existing is null) return ApiErrors.Conflict("邀请已接受，但成员关系不存在。");
            return Results.Json(ToMembershipDto(existing));
        }
        if (invitation.Status != InvitationStatus.PENDING)
            return ApiErrors.Conflict("邀请已失效，不能接受。", "INVITATION_INVALID");
        if (invitation.ExpiresAt <= now)
        {
            invitation.Status = InvitationStatus.EXPIRED;
            invitation.Version++;
            await db.SaveChangesAsync(ct);
            return ApiErrors.Conflict("邀请已过期。", "INVITATION_EXPIRED");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        invitation.Status = InvitationStatus.ACCEPTED;
        invitation.Version++;
        var membership = await db.Memberships.FirstOrDefaultAsync(
            m => m.ProjectId == invitation.ProjectId && m.UserId == actor.UserId, ct);
        if (membership is null)
        {
            membership = new Membership
            {
                ProjectId = invitation.ProjectId, UserId = actor.UserId, Role = "PARTICIPANT",
                JoinedAt = now, Active = true, Version = 1
            };
            db.Memberships.Add(membership);
        }
        else
        {
            membership.Active = true;
            membership.JoinedAt = now;
            membership.Version++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Json(ToMembershipDto(membership));
    }

    public async Task<IResult> DeclineAsync(ActorContext actor, Guid invitationId, CancellationToken ct)
    {
        var invitation = await db.Invitations.FirstOrDefaultAsync(
            i => i.Id == invitationId && i.InviteeId == actor.UserId, ct);
        if (invitation is null) return ApiErrors.NotFound();
        if (invitation.Status == InvitationStatus.DECLINED) return Results.NoContent();
        if (invitation.Status != InvitationStatus.PENDING || invitation.ExpiresAt <= Now)
            return ApiErrors.Conflict("邀请已失效，请刷新列表。");
        invitation.Status = InvitationStatus.DECLINED;
        invitation.Version++;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return ApiErrors.Conflict("邀请已更新，请刷新列表。"); }
        return Results.NoContent();
    }

    private static SharedProjectDto ToDto(SharedProject p, string role)
        => new(p.Id, p.Title, role, p.CreatedAt, p.Version);

    private static InvitationDto ToDto(Invitation i, string projectTitle, string inviterName)
        => new(i.Id, i.ProjectId, projectTitle, i.InviterId, inviterName, i.InviteeId,
            i.Status.ToString(), i.CreatedAt, i.ExpiresAt, i.Version);

    private static MembershipDto ToMembershipDto(Membership m)
        => new(m.ProjectId, m.UserId, m.Role, m.JoinedAt, m.Active, m.Version);
}
