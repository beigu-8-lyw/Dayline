namespace Dayline.Domain.Entities;

/// <summary>共享项目（SRS 表 14 SharedProject）。A 的职责范围，C 仅引用其 Id。</summary>
public class SharedProject : IVersioned
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public long Version { get; set; }
}
