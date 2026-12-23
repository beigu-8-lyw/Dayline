namespace Dayline.Notifications;

/// <summary>一条已由 UC45 领取、待桌面通知展示的到期提醒。</summary>
public sealed record ReminderNotification(Guid ReminderId, Guid ScheduleId, string Title, DateTime StartAtUtc)
{
    /// <summary>本地时区的开始时间（UC46 要求显示本地时区开始时间）。</summary>
    public DateTime StartAtLocal(TimeZoneInfo timeZone)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(StartAtUtc, DateTimeKind.Utc), timeZone);
}

/// <summary>UC45 原子领取接口返回的条目（对应 POST /api/v1/reminders/claim 的 items）。</summary>
public sealed record ClaimedReminder(Guid ReminderId, Guid ScheduleId, string Title, DateTime StartAt);

/// <summary>通知展示结果。</summary>
public enum NotificationOutcome
{
    /// <summary>已弹出 Windows 系统通知弹窗。</summary>
    Shown,
    /// <summary>系统通知被禁用或不可用，降级为应用内提示条。</summary>
    DegradedToInApp
}

/// <summary>平台通知能力的抽象：WPF 实现调用 Windows Toast，测试用假实现。</summary>
public interface IReminderNotificationPresenter
{
    Task<NotificationOutcome> ShowAsync(ReminderNotification notification, CancellationToken cancellationToken = default);
}

/// <summary>一次通知投递的留痕记录（UC46「记录状态」）。</summary>
public sealed record NotificationRecord(
    Guid ReminderId,
    Guid ScheduleId,
    string Title,
    NotificationOutcome Outcome,
    DateTime AtUtc,
    string? Detail = null);
