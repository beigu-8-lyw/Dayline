namespace Dayline.Domain.Entities;

/// <summary>日程分类（SRS 表 20 ScheduleCategory；UC43）。</summary>
public class ScheduleCategory : IVersioned
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    /// <summary>修剪后非空，1–50 字符，账号内唯一。</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>十六进制色值 #RRGGBB。</summary>
    public string Color { get; set; } = "#2563EB";
    public int SortOrder { get; set; }
    public long Version { get; set; }
}
