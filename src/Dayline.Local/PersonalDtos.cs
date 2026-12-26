namespace Dayline.Api.Contracts;

// ---------- 个人日程 ----------
public sealed record CreatePersonalScheduleRequest(
    string? Title, DateTimeOffset? StartAt, DateTimeOffset? EndAt, string? Description, Guid? CategoryId);

public sealed class PatchPersonalScheduleRequest
{
    public string? Title { get; set; }
    public DateTimeOffset? StartAt { get; set; }
    public DateTimeOffset? EndAt { get; set; }
    public string? Description { get; set; }
    public Guid? CategoryId { get; set; }
    public bool ClearCategory { get; set; }
}


public sealed record PersonalScheduleDto(
    Guid Id, string Title, string? Description, DateTime StartAt, DateTime EndAt,
    DateTime? CompletedAt, Guid? CategoryId, long Version, DateTime CreatedAt, DateTime UpdatedAt);

// ---------- 分类 ----------
public sealed record ScheduleCategoryRequest(string? Name, string? Color, int? SortOrder);
public sealed record ScheduleCategoryDto(Guid Id, string Name, string Color, int SortOrder, long Version);

// ---------- 提醒 ----------
public sealed record CreateReminderRequest(DateTimeOffset? RemindAt);
public sealed record ReminderDto(Guid Id, Guid ScheduleId, DateTime RemindAt, string ReminderType, string Status);
public sealed record ReminderClaimItem(Guid ReminderId, Guid ScheduleId, string Title, DateTime StartAt);
