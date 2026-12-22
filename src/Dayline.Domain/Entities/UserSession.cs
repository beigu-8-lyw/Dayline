namespace Dayline.Domain.Entities;

/// <summary>业务会话。</summary>
public class UserSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    /// <summary>只保存会话令牌的 SHA-256 摘要。</summary>
    public byte[] TokenHash { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? DeviceName { get; set; }

    public AppUser User { get; set; } = null!;
}
