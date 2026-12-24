namespace Dayline.Domain.Entities;

/// <summary>第三方身份绑定。</summary>
public class AuthIdentity
{
    public string Issuer { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public DateTime BoundAt { get; set; }

    public AppUser User { get; set; } = null!;
}
