namespace Dayline.Notifications;

/// <summary>
/// UC46：把 UC45 已领取的到期提醒派发到 Windows 系统通知。
///
/// 规则（SRS UC46 / BR22）：
/// - 按 reminderId 本地去重，同一提醒至多弹出一次；
/// - 系统通知被禁用或不可用时降级为应用内提示条并留痕；
/// - 通知点击后发出 NotificationActivated（由 UI 激活主窗口并定位到日程详情）；
/// - 不调用任何完成接口，日程保持原完成状态。
/// </summary>
public sealed class ReminderToastDispatcher
{
    private readonly IReminderClaimSource _claimSource;
    private readonly IReminderNotificationPresenter _presenter;
    private readonly IReminderNotificationStore _store;
    private readonly InAppBannerQueue _banners;
    private readonly TimeProvider _clock;

    /// <summary>用户点击通知时触发，参数为日程 id（UC46：激活主窗口并打开对应日程详情）。</summary>
    public event EventHandler<Guid>? NotificationActivated;

    /// <summary>每处理完一条领取结果后触发（便于 UI 刷新或测试观察）。</summary>
    public event EventHandler<NotificationRecord>? Recorded;

    public ReminderToastDispatcher(
        IReminderClaimSource claimSource,
        IReminderNotificationPresenter presenter,
        IReminderNotificationStore store,
        InAppBannerQueue banners,
        TimeProvider? clock = null)
    {
        _claimSource = claimSource;
        _presenter = presenter;
        _store = store;
        _banners = banners;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>一次轮询：领取 → 去重 → 展示 → 留痕。返回本轮新展示的通知记录。</summary>
    public async Task<IReadOnlyList<NotificationRecord>> PollOnceAsync(CancellationToken cancellationToken = default)
    {
        var claimed = await _claimSource.ClaimAsync(cancellationToken);
        var produced = new List<NotificationRecord>();
        foreach (var item in claimed)
        {
            if (_store.HasNotified(item.ReminderId)) continue; // 本地去重：已弹过就不再弹

            var notification = new ReminderNotification(item.ReminderId, item.ScheduleId, item.Title, item.StartAt);

            NotificationOutcome outcome;
            string? detail = null;
            try
            {
                outcome = await _presenter.ShowAsync(notification, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // 系统通知服务异常同样视为不可用 → 降级，不阻塞界面
                outcome = NotificationOutcome.DegradedToInApp;
                detail = ex.GetType().Name;
            }

            if (outcome == NotificationOutcome.DegradedToInApp)
                _banners.Enqueue(notification);

            // 无论 Shown 还是降级都已「处理过」，避免重复补弹已领取记录
            _store.MarkNotified(item.ReminderId);
            var record = new NotificationRecord(item.ReminderId, item.ScheduleId, item.Title, outcome,
                _clock.GetUtcNow().UtcDateTime, detail);
            _store.Record(record);
            produced.Add(record);
            Recorded?.Invoke(this, record);
        }
        return produced;
    }

    /// <summary>通知被点击：发出激活请求，供 UI 打开对应日程详情。</summary>
    public void Activate(Guid scheduleId) => NotificationActivated?.Invoke(this, scheduleId);

    /// <summary>当前留痕记录（状态：Shown / DegradedToInApp）。</summary>
    public IReadOnlyList<NotificationRecord> Records => _store.Records;
}
