using System.Text.Json;

namespace Dayline.Notifications;

/// <summary>提醒已通知记录：用于按 reminderId 本地去重（同一提醒至多弹一次）并留痕。</summary>
public interface IReminderNotificationStore
{
    bool HasNotified(Guid reminderId);
    void MarkNotified(Guid reminderId);
    void Record(NotificationRecord record);
    IReadOnlyList<NotificationRecord> Records { get; }
}

/// <summary>内存实现：供测试与临时演示使用。</summary>
public sealed class InMemoryReminderNotificationStore : IReminderNotificationStore
{
    private readonly HashSet<Guid> _notified = new();
    private readonly List<NotificationRecord> _records = new();

    public bool HasNotified(Guid reminderId) => _notified.Contains(reminderId);
    public void MarkNotified(Guid reminderId) => _notified.Add(reminderId);
    public void Record(NotificationRecord record) => _records.Add(record);
    public IReadOnlyList<NotificationRecord> Records => _records;
}

/// <summary>
/// 文件实现：把已通知的 reminderId 与留痕写入本地 JSON 文件，
/// 使客户端重启后同一提醒仍不会重复弹窗（UC46 后置条件）。
/// 文件位置由调用方提供（例如 %LOCALAPPDATA%\Dayline\notifications.json），不进入仓库。
/// </summary>
public sealed class FileReminderNotificationStore : IReminderNotificationStore
{
    private readonly string _path;
    private readonly HashSet<Guid> _notified = new();
    private readonly List<NotificationRecord> _records = new();
    private readonly object _gate = new();

    private sealed class State
    {
        public List<Guid> Notified { get; set; } = new();
        public List<NotificationRecord> Records { get; set; } = new();
    }

    public FileReminderNotificationStore(string path)
    {
        _path = path;
        Load();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var state = JsonSerializer.Deserialize<State>(File.ReadAllText(_path));
            if (state is null) return;
            foreach (var id in state.Notified) _notified.Add(id);
            _records.AddRange(state.Records);
        }
        catch (Exception) { /* 损坏的文件不应阻止客户端启动 */ }
    }

    private void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var state = new State { Notified = _notified.ToList(), Records = _records.ToList() };
            File.WriteAllText(_path, JsonSerializer.Serialize(state));
        }
        catch (Exception) { /* 本地留痕失败不阻塞通知展示 */ }
    }

    public bool HasNotified(Guid reminderId) { lock (_gate) return _notified.Contains(reminderId); }
    public void MarkNotified(Guid reminderId) { lock (_gate) { _notified.Add(reminderId); Save(); } }
    public void Record(NotificationRecord record) { lock (_gate) { _records.Add(record); Save(); } }
    public IReadOnlyList<NotificationRecord> Records { get { lock (_gate) return _records.ToList(); } }
}
