namespace Dayline.Notifications;

/// <summary>系统通知不可用时的降级提示条队列（UC46 备选与异常）。</summary>
public sealed class InAppBannerQueue
{
    private readonly List<ReminderNotification> _items = new();
    private readonly object _gate = new();

    public event EventHandler<ReminderNotification>? BannerAdded;

    public void Enqueue(ReminderNotification notification)
    {
        lock (_gate) _items.Add(notification);
        BannerAdded?.Invoke(this, notification);
    }

    public IReadOnlyList<ReminderNotification> Items { get { lock (_gate) return _items.ToList(); } }

    public bool TryDequeue(out ReminderNotification? notification)
    {
        lock (_gate)
        {
            if (_items.Count == 0) { notification = null; return false; }
            notification = _items[0];
            _items.RemoveAt(0);
            return true;
        }
    }
}
