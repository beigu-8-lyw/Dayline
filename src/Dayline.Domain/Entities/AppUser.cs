namespace Dayline.Domain.Entities;

/// <summary>应用账号。</summary>
public class AppUser : IVersioned
{
    public Guid Id { get; set; }
    public string? LoginName { get; set; }
    public string? PasswordHash { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public long Version { get; set; }
}
