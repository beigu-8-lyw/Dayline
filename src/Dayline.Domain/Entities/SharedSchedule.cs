using Dayline.Domain.Enums;

namespace Dayline.Domain.Entities;

/// <summary>共享项目日程（SRS 表 17 SharedSchedule；UC34–UC39）。</summary>
public class SharedSchedule : IVersioned
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    /// <summary>发布者，本项目成员。</summary>
    public Guid PublisherId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    /// <summary>发布后固定，不因修改而变化。</summary>
    public ScheduleScope Scope { get; set; }
    public SharedScheduleStatus Status { get; set; } = SharedScheduleStatus.PUBLISHED;
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public long Version { get; set; }

    public bool IsActiveListVisible => Status != SharedScheduleStatus.CANCELLED;
}
