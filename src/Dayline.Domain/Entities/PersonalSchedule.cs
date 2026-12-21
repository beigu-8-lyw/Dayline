namespace Dayline.Domain.Entities;

/// <summary>个人日程（SRS 表 13 PersonalSchedule；UC20–UC24、UC43–UC45）。</summary>
public class PersonalSchedule : IVersioned
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>开始时刻（UTC），含边界。</summary>
    public DateTime StartAt { get; set; }
    /// <summary>结束时刻（UTC），不含边界。</summary>
    public DateTime EndAt { get; set; }
    /// <summary>手动完成时间；空为未完成（BR07：手动标记，重复标记保留首次时间）。</summary>
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>未分类为空，分类须归本人。</summary>
    public Guid? CategoryId { get; set; }
    public long Version { get; set; }

    public bool IsCompleted => CompletedAt is not null;

    /// <summary>标记完成：幂等，重复提交保留首次完成时间，不修改原时段。</summary>
    public void MarkCompleted(DateTime nowUtc)
    {
        if (CompletedAt is not null) return;
        CompletedAt = nowUtc;
    }

    /// <summary>撤销完成（清空完成时间）。</summary>
    public void Reopen()
    {
        CompletedAt = null;
    }
}
