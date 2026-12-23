namespace Dayline.Api.Contracts;

//----------账号登录注册与授权-------
public sealed record LoginRequest(string? Email, string? Password);
public sealed record LoginResponse(string Token);
    
public sealed record RegisterRequest(string? Email , string? Password,string? DisplayName,DateTime? TimeZone);
public sealed record RegisterResponse(string Token);

public sealed record UserProfileDto(Guid Id, string DisplayName, string Email, string TimeZone);

public sealed record AuthSessionResponse(string SessionToken, DateTime ExpiresAt, UserProfileDto User);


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
}

public sealed record CompletionRequest(bool Completed);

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

// ---------- 共享日程 ----------
public sealed record PublishSharedScheduleRequest(
    string? Title, DateTimeOffset? StartAt, DateTimeOffset? EndAt, string? Scope, IEnumerable<Guid>? RecipientIds);

public sealed class PatchSharedScheduleRequest
{
    public string? Title { get; set; }
    public DateTimeOffset? StartAt { get; set; }
    public DateTimeOffset? EndAt { get; set; }
}

public sealed record SharedScheduleDto(
    Guid Id, Guid ProjectId, Guid PublisherId, string Title, DateTime StartAt, DateTime EndAt,
    string Scope, string Status, DateTime? CompletedAt, DateTime? CancelledAt, long Version,
    IReadOnlyList<Guid>? RecipientIds = null);
