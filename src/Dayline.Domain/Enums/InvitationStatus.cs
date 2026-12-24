namespace Dayline.Domain.Enums;

/// <summary>共享项目邀请状态（SRS 表 16 Invitation）。</summary>
public enum InvitationStatus
{
    PENDING,
    ACCEPTED,
    DECLINED,
    REVOKED,
    EXPIRED
}
