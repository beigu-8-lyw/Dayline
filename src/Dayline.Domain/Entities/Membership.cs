namespace Dayline.Domain.Entities;

/// <summary>
/// 共享项目成员（SRS 表 15 Membership）。由 SharedProjectService 维护
/// （创建项目写入 INITIATOR、接受邀请写入/复用 PARTICIPANT），
/// 共享日程可见性判定通过 ScheduleAccessPolicy 只读引用。
/// </summary>
public class Membership : IVersioned
{
    public Guid ProjectId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = "PARTICIPANT";
    public DateTime JoinedAt { get; set; }
    public bool Active { get; set; } = true;
    public long Version { get; set; }
}
