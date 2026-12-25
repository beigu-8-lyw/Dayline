using System.Windows;
using Dayline.Notifications;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.UI.Notifications;

namespace Dayline.Client;

/// <summary>
/// 用 Microsoft.Toolkit.Uwp.Notifications 弹出 Windows 系统通知（Toast）。
/// 系统通知被禁用或不可用时返回 DegradedToInApp，由 ReminderToastDispatcher 降级到应用内提示条。
/// </summary>
public sealed class WindowsToastNotificationService : IReminderNotificationPresenter, IDisposable
{
    internal TimeZoneInfo DisplayZone { get; set; }
    private readonly string _appId;
    private readonly Action<Guid>? _onActivated;

    public WindowsToastNotificationService(TimeZoneInfo? timeZone = null, Action<Guid>? onActivated = null, string? appId = null)
    {
        DisplayZone = timeZone ?? TimeZoneInfo.Local;
        _onActivated = onActivated;
        _appId = appId ?? "Dayline";
        try { ToastNotificationManagerCompat.OnActivated += OnToastActivated; }
        catch (Exception) { unavailable = true; }
    }

    private readonly bool unavailable;
    public void Dispose()
    {
        if (!unavailable) ToastNotificationManagerCompat.OnActivated -= OnToastActivated;
    }

    private void OnToastActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var args = ToastArguments.Parse(e.Argument);
        if (args.TryGetValue("scheduleId", out var raw) && Guid.TryParse(raw, out var scheduleId))
            _onActivated?.Invoke(scheduleId);
    }

    public Task<NotificationOutcome> ShowAsync(ReminderNotification notification, CancellationToken cancellationToken = default)
    {
        if (unavailable) return Task.FromResult(NotificationOutcome.DegradedToInApp);
        try
        {
            var localStart = notification.StartAtLocal(DisplayZone);
            new ToastContentBuilder()
                .AddArgument("scheduleId", notification.ScheduleId.ToString())
                .AddText(notification.Title)
                .AddText($"开始时间：{localStart:yyyy-MM-dd HH:mm}")
                .Show();
            return Task.FromResult(NotificationOutcome.Shown);
        }
        catch (Exception)
        {
            // 系统通知被禁用 / 服务不可用 → 降级为应用内提示条
            return Task.FromResult(NotificationOutcome.DegradedToInApp);
        }
    }
}
