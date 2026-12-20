namespace Dayline.Domain.Entities;

/// <summary>
/// 共享项目成员（SRS 表 15 Membership）。属 A 的职责范围，
/// 此处仅提供 C 的共享日程可见性判定所需的最小只读投影。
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
