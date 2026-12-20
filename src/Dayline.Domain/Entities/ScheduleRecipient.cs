namespace Dayline.Domain.Entities;

/// <summary>定向日程接收人（SRS 表 18 ScheduleRecipient；UC34–UC39）。</summary>
public class ScheduleRecipient
{
    public Guid ScheduleId { get; set; }
    public Guid UserId { get; set; }
    public Guid ProjectId { get; set; }
    public DateTime AddedAt { get; set; }
}
