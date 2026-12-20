using Dayline.Domain.Enums;

namespace Dayline.Domain.Entities;

/// <summary>日程提醒（SRS 表 21 ScheduleReminder；UC44–UC45）。</summary>
public class ScheduleReminder : IVersioned
{
    public Guid Id { get; set; }
    public Guid ScheduleId { get; set; }
    /// <summary>提醒时刻（UTC）；保存时须晚于现在且不晚于日程开始。</summary>
    public DateTime RemindAt { get; set; }
    /// <summary>渠道固定 IN_APP。</summary>
    public string ReminderType { get; set; } = "IN_APP";
    public ReminderStatus Status { get; set; } = ReminderStatus.PENDING;
    public long Version { get; set; }
}
