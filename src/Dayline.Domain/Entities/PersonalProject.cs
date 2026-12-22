using Dayline.Domain.Enums;

namespace Dayline.Domain.Entities;

/// <summary>个人项目。</summary>
public class PersonalProject : IVersioned
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? AreaId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PersonalProjectStatus Status { get; set; } = PersonalProjectStatus.ACTIVE;
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public long Version { get; set; }

    public AppUser Owner { get; set; } = null!;
    public Area? Area { get; set; }
}
