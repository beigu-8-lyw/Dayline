using System.Collections.ObjectModel;

namespace Dayline.Client;

/// <summary>个人日程条目（视图模型）。</summary>
public sealed class ScheduleItemViewModel : ObservableObject
{
    private string _title = string.Empty;
    private bool _isCompleted;
    public Guid Id { get; init; }
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public bool IsCompleted { get => _isCompleted; set => SetProperty(ref _isCompleted, value); }
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public string TimeRangeText => $"{StartAt:HH:mm}–{EndAt:HH:mm}";
}

/// <summary>
/// 「今天」视图的日程卡片组件（分工文件建议由 C 承担）。
/// 只读投影：不复制日程，勾选完成/改期直接调用原记录接口（BR14）。
/// </summary>
public sealed class TodayScheduleViewModel : ObservableObject
{
    private string _emptyText = "今天没有日程";
    public ObservableCollection<ScheduleItemViewModel> Items { get; } = new();
    public string EmptyText { get => _emptyText; set => SetProperty(ref _emptyText, value); }
    public bool IsEmpty => Items.Count == 0;

    public void Replace(IEnumerable<ScheduleItemViewModel> items)
    {
        Items.Clear();
        foreach (var i in items) Items.Add(i);
        OnPropertyChanged(nameof(IsEmpty));
    }

    public RelayCommand CompleteCommand => new(async _ =>
    {
        if (_ is ScheduleItemViewModel item) { item.IsCompleted = true; }
        await Task.CompletedTask;
    });
}

/// <summary>日程编辑表单视图模型：草稿与 412 冲突恢复（设计 §10.3）。</summary>
public sealed class ScheduleEditViewModel : ObservableObject
{
    private string _title = string.Empty;
    private string? _etag;
    private string? _conflictMessage;
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string? ETag { get => _etag; set => SetProperty(ref _etag, value); }
    public string? ConflictMessage { get => _conflictMessage; set => SetProperty(ref _conflictMessage, value); }

    /// <summary>412 版本冲突：保留草稿并提示重新加载（不静默覆盖）。</summary>
    public void OnVersionConflict(string message = "内容已被他人修改，请重新加载后再提交。")
        => ConflictMessage = message;

    public void ClearConflict() => ConflictMessage = null;
}
