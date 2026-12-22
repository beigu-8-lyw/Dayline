namespace Dayline.Domain.Entities;

/// <summary>项目内分组。</summary>
public class ProjectHeading : IVersioned
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
    public long Version { get; set; }

    public PersonalProject Project { get; set; } = null!;
}
