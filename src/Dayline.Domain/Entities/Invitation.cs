using Dayline.Domain.Enums;

namespace Dayline.Domain.Entities;

/// <summary>
/// 共享项目邀请（SRS 表 16 Invitation；UC32–UC33）。
/// 仅指定受邀账号可处理；接受前不赋予任何项目访问权。
/// </summary>
public class Invitation : IVersioned
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    /// <summary>邀请者，通过复合外键关联本项目成员。</summary>
    public Guid InviterId { get; set; }
    /// <summary>受邀账号。</summary>
    public Guid InviteeId { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.PENDING;
    public DateTime CreatedAt { get; set; }
    /// <summary>接受邀请的截止时刻。</summary>
    public DateTime ExpiresAt { get; set; }
    public long Version { get; set; }

    /// <summary>是否仍可被接受：PENDING 且未过期。</summary>
    public bool IsAcceptable(DateTime nowUtc) => Status == InvitationStatus.PENDING && nowUtc < ExpiresAt;
}
