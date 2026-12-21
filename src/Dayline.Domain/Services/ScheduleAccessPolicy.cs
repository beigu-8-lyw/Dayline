using Dayline.Domain.Entities;
using Dayline.Domain.Enums;

namespace Dayline.Domain.Services;

/// <summary>
/// 共享日程统一可见性谓词（设计 §9.3）。
/// VisibleTo(U) 充要条件：U 是 S.projectId 的当前有效成员（Membership.active = 1），
/// 并且满足 ① scope == ALL_MEMBERS ② publisherId == U ③ (S.id, U) 在 ScheduleRecipient 中。
/// 即使 U 是项目 INITIATOR，未入选定向日程且非发布者也一律不可见（返回 404）。
/// </summary>
public static class ScheduleAccessPolicy
{
    public static bool VisibleTo(
        SharedSchedule schedule,
        Guid userId,
        bool isActiveMember,
        IReadOnlySet<Guid> recipientUserIds)
    {
        if (!isActiveMember) return false;
        if (schedule.Scope == ScheduleScope.ALL_MEMBERS) return true;
        if (schedule.PublisherId == userId) return true;
        return recipientUserIds.Contains(userId);
    }
}
