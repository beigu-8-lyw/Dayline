namespace Dayline.Domain.Entities;

/// <summary>个人领域分区。</summary>
public class Area : IVersioned
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public long Version { get; set; }

    public AppUser Owner { get; set; } = null!;
}
