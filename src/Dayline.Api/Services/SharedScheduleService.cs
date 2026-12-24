using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

/// <summary>
/// 共享项目日程（UC34–UC39）：统一可见性谓词、幂等发布、乐观锁与状态转换。
/// 成员资格由 Membership 表（A 的构件）提供，这里只读引用。
/// </summary>
public sealed class SharedScheduleService
{
    private readonly DaylineDbContext _db;
    private readonly TimeProvider _clock;
    public SharedScheduleService(DaylineDbContext db, TimeProvider clock) { _db = db; _clock = clock; }
    private DateTime NowUtc => _clock.GetUtcNow().UtcDateTime;

    private async Task<bool> IsActiveMemberAsync(Guid projectId, Guid userId, CancellationToken ct)
        => await _db.Memberships.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId && m.Active, ct);

    private async Task<IReadOnlySet<Guid>> RecipientsAsync(Guid scheduleId, CancellationToken ct)
        => (await _db.ScheduleRecipients.Where(r => r.ScheduleId == scheduleId).Select(r => r.UserId).ToListAsync(ct)).ToHashSet();

    /// <summary>列表：当前账号是项目有效成员；VisibleTo 过滤；status ≠ CANCELLED；按 (startAt, id) 排序。</summary>
    public async Task<IResult> ListAsync(ActorContext actor, Guid projectId, CancellationToken ct)
    {
        if (!await IsActiveMemberAsync(projectId, actor.UserId, ct)) return ApiErrors.NotFound();

        var schedules = await _db.SharedSchedules.AsNoTracking()
            .Where(s => s.ProjectId == projectId && s.Status != SharedScheduleStatus.CANCELLED)
            .OrderBy(s => s.StartAt).ThenBy(s => s.Id)
            .ToListAsync(ct);

        var ids = schedules.Select(s => s.Id).ToList();
        var recipients = await _db.ScheduleRecipients.Where(r => ids.Contains(r.ScheduleId)).ToListAsync(ct);
        var bySchedule = recipients.GroupBy(r => r.ScheduleId).ToDictionary(g => g.Key, g => g.Select(x => x.UserId).ToHashSet());

        var visible = schedules.Where(s => ScheduleAccessPolicy.VisibleTo(
            s, actor.UserId, true, bySchedule.TryGetValue(s.Id, out var set) ? set : new HashSet<Guid>())).ToList();

        var items = visible.Select(s => ToDto(s, bySchedule.TryGetValue(s.Id, out var rs) ? rs.ToArray() : null)).ToList();
        return Results.Json(new { items, nextCursor = (string?)null });
    }

    public async Task<IResult> GetAsync(ActorContext actor, Guid id, CancellationToken ct)
    {
        var s = await _db.SharedSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return ApiErrors.NotFound();
        var isMember = await IsActiveMemberAsync(s.ProjectId, actor.UserId, ct);
        var recipients = await RecipientsAsync(s.Id, ct);
        if (!ScheduleAccessPolicy.VisibleTo(s, actor.UserId, isMember, recipients)) return ApiErrors.NotFound();
        return Detail(s, recipients);
    }

    /// <summary>
    /// 发布共享日程（UC35 / UC39）：
    /// 校验标题、时间、scope 与接收名单 → 校验 Idempotency-Key 摘要 → 同一事务写入日程、接收人与回执。
    /// </summary>
    public async Task<IResult> PublishAsync(ActorContext actor, Guid projectId, PublishSharedScheduleRequest req,
        string? idempotencyKey, CancellationToken ct)
    {
        if (!await IsActiveMemberAsync(projectId, actor.UserId, ct)) return ApiErrors.Forbidden("非项目有效成员，不能发布日程。");

        var title = (req.Title ?? string.Empty).Trim();
        if (title.Length == 0) return ApiErrors.Validation("标题不能为空。", "title");
        if (title.Length > 200) return ApiErrors.Validation("标题不能超过 200 字符。", "title");
        if (req.StartAt is null || req.EndAt is null) return ApiErrors.Validation("开始与结束时间必填。", "startAt");
        var start = req.StartAt!.Value.UtcDateTime;
        var end = req.EndAt!.Value.UtcDateTime;
        if (!ScheduleRules.IsValidRange(start, end)) return ApiErrors.Validation("结束时间必须晚于开始时间。", "endAt");

        ScheduleScope scope;
        if (string.Equals(req.Scope, "ALL_MEMBERS", StringComparison.Ordinal)) scope = ScheduleScope.ALL_MEMBERS;
        else if (string.Equals(req.Scope, "TARGETED_MEMBERS", StringComparison.Ordinal)) scope = ScheduleScope.TARGETED_MEMBERS;
        else return ApiErrors.Validation("scope 须为 ALL_MEMBERS 或 TARGETED_MEMBERS。", "scope");

        var recipientIds = (req.RecipientIds ?? Enumerable.Empty<Guid>()).Distinct().ToList();
        if (scope == ScheduleScope.ALL_MEMBERS && recipientIds.Count > 0)
            return ApiErrors.Validation("ALL_MEMBERS 的 recipientIds 必须为空。", "recipientIds");
        if (scope == ScheduleScope.TARGETED_MEMBERS && recipientIds.Count == 0)
            return ApiErrors.Validation("TARGETED_MEMBERS 至少需要 1 名接收人。", "recipientIds");

        var hash = PayloadHash.Compute(projectId, title, start, end, scope.ToString(), recipientIds);

        // 幂等：同键同摘要 → 返回既有日程；同键异摘要 → 409
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var receipt = await _db.RequestReceipts.FirstOrDefaultAsync(
                r => r.UserId == actor.UserId && r.Operation == "SharedSchedule.Create" && r.RequestKey == idempotencyKey, ct);
            if (receipt is not null)
            {
                if (receipt.PayloadHash != hash) return ApiErrors.Conflict("相同 Idempotency-Key 的请求内容不一致。", "IDEMPOTENCY_MISMATCH");
                var existing = await _db.SharedSchedules.FirstOrDefaultAsync(s => s.Id == receipt.ResourceId, ct);
                if (existing is not null)
                {
                    var recs = await RecipientsAsync(existing.Id, ct);
                    var stillMember = await IsActiveMemberAsync(existing.ProjectId, actor.UserId, ct);
                    if (!ScheduleAccessPolicy.VisibleTo(existing, actor.UserId, stillMember, recs)) return ApiErrors.NotFound();
                    return Detail(existing, recs, 201);
                }
            }
        }

        // 校验全部接收人是本项目有效成员（任一不满足 → 422，整体不提交）
        if (scope == ScheduleScope.TARGETED_MEMBERS)
        {
            var valid = await _db.Memberships.Where(m => m.ProjectId == projectId && m.Active
                    && recipientIds.Contains(m.UserId))
                .Select(m => m.UserId).ToListAsync(ct);
            if (valid.Count != recipientIds.Count) return ApiErrors.Validation("接收人须为本项目有效成员。", "recipientIds");
        }

        var now = NowUtc;
        var s = new SharedSchedule
        {
            Id = Guid.NewGuid(), ProjectId = projectId, PublisherId = actor.UserId, Title = title,
            StartAt = start, EndAt = end, Scope = scope, Status = SharedScheduleStatus.PUBLISHED,
            CreatedAt = now, UpdatedAt = now, Version = 1
        };

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        _db.SharedSchedules.Add(s);
        foreach (var uid in recipientIds)
            _db.ScheduleRecipients.Add(new ScheduleRecipient { ScheduleId = s.Id, UserId = uid, ProjectId = projectId, AddedAt = now });
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            _db.RequestReceipts.Add(new RequestReceipt
            {
                UserId = actor.UserId, Operation = "SharedSchedule.Create", RequestKey = idempotencyKey!,
                PayloadHash = hash, ResourceId = s.Id, CreatedAt = now
            });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Detail(s, recipientIds, 201);
    }

    /// <summary>修改：VisibleTo 实时校验；仅 PUBLISHED 可改；If-Match 版本校验；scope/publisher 不变。</summary>
    public async Task<IResult> PatchAsync(ActorContext actor, Guid id, PatchSharedScheduleRequest req, string? ifMatch, CancellationToken ct)
    {
        var s = await _db.SharedSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return ApiErrors.NotFound();
        var isMember = await IsActiveMemberAsync(s.ProjectId, actor.UserId, ct);
        var recipients = await RecipientsAsync(s.Id, ct);
        if (!ScheduleAccessPolicy.VisibleTo(s, actor.UserId, isMember, recipients)) return ApiErrors.NotFound();

        if (!SharedScheduleTransitions.CanEdit(s, out var err)) return ApiErrors.Conflict(err!);
        if (!ETags.Matches(ifMatch, s.Version)) return ApiErrors.PreconditionFailed();

        var title = req.Title is null ? s.Title : req.Title.Trim();
        if (title.Length == 0) return ApiErrors.Validation("标题不能为空。", "title");
        if (title.Length > 200) return ApiErrors.Validation("标题不能超过 200 字符。", "title");
        var start = req.StartAt?.UtcDateTime ?? s.StartAt;
        var end = req.EndAt?.UtcDateTime ?? s.EndAt;
        if (!ScheduleRules.IsValidRange(start, end)) return ApiErrors.Validation("结束时间必须晚于开始时间。", "endAt");

        s.Title = title; s.StartAt = start; s.EndAt = end; s.UpdatedAt = NowUtc; s.Version++;
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return ApiErrors.PreconditionFailed(); }
        return Detail(s, recipients);
    }

    public async Task<IResult> CompleteAsync(ActorContext actor, Guid id, string? ifMatch, CancellationToken ct)
        => await TransitionAsync(actor, id, complete: true, ifMatch, ct);

    public async Task<IResult> CancelAsync(ActorContext actor, Guid id, string? ifMatch, CancellationToken ct)
        => await TransitionAsync(actor, id, complete: false, ifMatch, ct);

    private async Task<IResult> TransitionAsync(ActorContext actor, Guid id, bool complete, string? ifMatch, CancellationToken ct)
    {
        var s = await _db.SharedSchedules.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return ApiErrors.NotFound();
        var isMember = await IsActiveMemberAsync(s.ProjectId, actor.UserId, ct);
        var recipients = await RecipientsAsync(s.Id, ct);
        if (!ScheduleAccessPolicy.VisibleTo(s, actor.UserId, isMember, recipients)) return ApiErrors.NotFound();

        var target = complete ? SharedScheduleStatus.COMPLETED : SharedScheduleStatus.CANCELLED;
        if (s.Status == target) return Detail(s, recipients);
        if (complete && s.Status == SharedScheduleStatus.CANCELLED) return ApiErrors.Conflict("已取消的日程不能完成。");
        if (!ETags.Matches(ifMatch, s.Version)) return ApiErrors.PreconditionFailed();

        var now = NowUtc;
        bool ok = complete ? SharedScheduleTransitions.TryComplete(s, now, out var err) : SharedScheduleTransitions.TryCancel(s, now, out err);
        if (!ok) return ApiErrors.Conflict(err ?? "状态冲突。");
        s.Version++;
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            _db.Entry(s).State = EntityState.Detached;
            var current = await _db.SharedSchedules.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (current == null || !ScheduleAccessPolicy.VisibleTo(current, actor.UserId,
                await IsActiveMemberAsync(current.ProjectId, actor.UserId, ct), recipients)) return ApiErrors.NotFound();
            if (current.Status == target) return Detail(current, recipients);
            return current.Status == SharedScheduleStatus.CANCELLED
                ? ApiErrors.Conflict("已取消的日程不能完成。") : ApiErrors.PreconditionFailed();
        }
        return Detail(s, recipients);
    }

    private static IResult Detail(SharedSchedule s, IEnumerable<Guid> recipients, int status = 200) =>
        new ETagResult(Results.Json(ToDto(s, recipients.ToArray()), statusCode: status), ETags.Format(s.Version));

    internal static SharedScheduleDto ToDto(SharedSchedule s, IReadOnlyList<Guid>? recipientIds = null) => new(
        s.Id, s.ProjectId, s.PublisherId, s.Title, s.StartAt, s.EndAt, s.Scope.ToString(), s.Status.ToString(),
        s.CompletedAt, s.CancelledAt, s.Version, recipientIds);
}
