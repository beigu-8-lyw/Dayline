using Dayline.Domain.Entities;
using Dayline.Domain.Enums;

namespace Dayline.Domain.Services;

/// <summary>
/// 共享日程状态转换（设计 §9.4 状态转换矩阵）。
/// PUBLISHED → COMPLETED / CANCELLED；已完成或已取消后不可再改（返回 409）。
/// 目标已达：幂等返回原时间。
/// </summary>
public static class SharedScheduleTransitions
{
    /// <summary>标记完成。返回 false 表示目标状态非法（如已取消）。</summary>
    public static bool TryComplete(SharedSchedule schedule, DateTime nowUtc, out string? error)
    {
        if (schedule.Status == SharedScheduleStatus.COMPLETED) { error = null; return true; } // 幂等
        if (schedule.Status == SharedScheduleStatus.CANCELLED) { error = "已取消的日程不能完成。"; return false; }
        schedule.Status = SharedScheduleStatus.COMPLETED;
        schedule.CompletedAt = nowUtc;
        schedule.UpdatedAt = nowUtc;
        error = null;
        return true;
    }

    /// <summary>取消日程。已取消幂等返回 true。</summary>
    public static bool TryCancel(SharedSchedule schedule, DateTime nowUtc, out string? error)
    {
        if (schedule.Status == SharedScheduleStatus.CANCELLED) { error = null; return true; } // 幂等
        schedule.Status = SharedScheduleStatus.CANCELLED;
        schedule.CancelledAt = nowUtc;
        schedule.UpdatedAt = nowUtc;
        error = null;
        return true;
    }

    /// <summary>仅 PUBLISHED 状态可修改内容。</summary>
    public static bool CanEdit(SharedSchedule schedule, out string? error)
    {
        if (schedule.Status != SharedScheduleStatus.PUBLISHED)
        {
            error = "仅 PUBLISHED 状态的日程可修改。";
            return false;
        }
        error = null;
        return true;
    }
}
