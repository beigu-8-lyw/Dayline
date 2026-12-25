using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Dayline.Notifications;

namespace Dayline.Client;

/// <summary>
/// UC46 桌面端交互：手动/周期领取到期提醒，调用 Windows Toast；
/// 系统通知不可用时显示应用内提示条；点击通知后请求打开对应日程详情。
/// </summary>
public partial class ReminderCenterControl : UserControl
{
    private WindowsToastNotificationService? toast;
    internal void UseZone(TimeZoneInfo zone)
    {
        timeZone = zone;
        if (toast != null) toast.DisplayZone = zone;
        Refresh();
    }

    internal void Disconnect() => toast?.Dispose();
    private ReminderToastDispatcher? dispatcher;
    private InAppBannerQueue? banners;
    private TimeZoneInfo timeZone = TimeZoneInfo.Local;

    /// <summary>点击通知（或「打开日程详情」）时触发，参数为日程 id。</summary>
    public event EventHandler<Guid>? OpenScheduleRequested;

    public ReminderCenterControl()
    {
        InitializeComponent();
    }

    public ReminderToastDispatcher? ToastDispatcher => dispatcher;

    public async Task ConnectAsync(HttpClient http, IReminderNotificationPresenter? presenter = null,
        IReminderNotificationStore? store = null)
    {
        var claim = new HttpReminderClaimSource(http);
        presenter ??= toast = new WindowsToastNotificationService(timeZone, sid => OpenScheduleRequested?.Invoke(this, sid));
        store ??= new FileReminderNotificationStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dayline", "notifications.json"));
        banners = new InAppBannerQueue();
        dispatcher = new ReminderToastDispatcher(claim, presenter, store, banners);
        dispatcher.Recorded += (_, _) => Refresh();
        dispatcher.NotificationActivated += (_, sid) => OpenScheduleRequested?.Invoke(this, sid);
        banners.BannerAdded += (_, _) => Refresh();
        Refresh();
        await Task.CompletedTask;
    }

    private async void CheckNow(object sender, RoutedEventArgs e)
    {
        if (dispatcher is null) return;
        Notice.Text = "";
        try
        {
            var produced = await dispatcher.PollOnceAsync();
            Status.Text = produced.Count == 0
                ? "没有新的到期提醒。"
                : $"已处理 {produced.Count} 条提醒（系统通知或应用内提示）。";
        }
        catch (Exception ex)
        {
            Notice.Text = $"领取提醒失败：{ex.Message}";
        }
        Refresh();
    }

    private void OpenSelectedDetail(object sender, RoutedEventArgs e)
    {
        if (Banners.SelectedItem is BannerItem item)
            OpenScheduleRequested?.Invoke(this, item.ScheduleId);
    }

    private void Refresh()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.InvokeAsync(Refresh); return; }
        if (dispatcher is null) return;
        Banners.ItemsSource = banners?.Items.Select(n => new BannerItem
        {
            ScheduleId = n.ScheduleId,
            Title = n.Title,
            TimeText = n.StartAtLocal(timeZone).ToString("yyyy-MM-dd HH:mm")
        }).ToList();
        Records.ItemsSource = dispatcher.Records
            .Select(r => $"{TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(r.AtUtc, DateTimeKind.Utc), timeZone):MM-dd HH:mm}  {r.Title}  →  {(r.Outcome == NotificationOutcome.Shown ? "Windows 通知" : "应用内提示条（降级）")}")
            .ToList();
    }

    private sealed class BannerItem
    {
        public Guid ScheduleId { get; init; }
        public string Title { get; init; } = "";
        public string TimeText { get; init; } = "";
    }
}
