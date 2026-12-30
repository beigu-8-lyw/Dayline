using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Dayline.Client;

public partial class TaskWorkspace : UserControl
{
    private record CategoryChoice(Guid? Id, string Name);

    private static readonly string[] HourChoices = ["--", .. Enumerable.Range(0, 24).Select(h => h.ToString("00"))];
    private static readonly string[] MinuteChoices = ["--", .. Enumerable.Range(0, 60).Select(m => m.ToString("00"))];
    private bool syncingTime;

    private void SyncTimeMode(bool userInitiated)
    {
        if (StartRow == null || DueRow == null) return;
        var allDay = AllDay.IsChecked == true;
        var someday = Someday.IsChecked == true;
        if (userInitiated)
        {
            if (someday)
            {
                syncingTime = true;
                Planned.SelectedDate = null;
                Due.SelectedDate = null;
                SetTime(StartHour, StartMinute, null);
                SetTime(DueHour, DueMinute, null);
                syncingTime = false;
            }
            else if (allDay)
            {
                syncingTime = true;
                SetTime(StartHour, StartMinute, null);
                SetTime(DueHour, DueMinute, null);
                syncingTime = false;
            }
        }
        var editable = !allDay && !someday;
        StartRow.IsEnabled = editable;
        DueRow.IsEnabled = editable;
        StartRow.Opacity = editable ? 1.0 : 0.48;
        DueRow.Opacity = editable ? 1.0 : 0.48;
        if (NaturalDateCard != null)
        {
            NaturalDateCard.IsEnabled = editable;
            NaturalDateCard.Opacity = editable ? 1.0 : 0.48;
        }
    }

    private void AllDayChanged(object sender, RoutedEventArgs e)
    {
        if (syncingTime) return;
        if (AllDay.IsChecked == true && Someday.IsChecked == true)
        {
            syncingTime = true;
            Someday.IsChecked = false;
            syncingTime = false;
        }
        SyncTimeMode(userInitiated: !loading);
    }

    private void SomedayChanged(object sender, RoutedEventArgs e)
    {
        if (syncingTime) return;
        if (Someday.IsChecked == true && AllDay.IsChecked == true)
        {
            syncingTime = true;
            AllDay.IsChecked = false;
            syncingTime = false;
        }
        SyncTimeMode(userInitiated: !loading);
    }

    private static void SetTime(ComboBox hourBox, ComboBox minuteBox, TimeOnly? value)
    {
        hourBox.SelectedItem = value is TimeOnly t ? t.Hour.ToString("00") : "--";
        minuteBox.SelectedItem = value is TimeOnly m ? m.Minute.ToString("00") : "--";
    }

    private static string? ReadTime(ComboBox hourBox, ComboBox minuteBox)
    {
        var h = hourBox.SelectedItem as string;
        var m = minuteBox.SelectedItem as string;
        if ((string.IsNullOrEmpty(h) || h == "--") && (string.IsNullOrEmpty(m) || m == "--")) return null;
        var hh = string.IsNullOrEmpty(h) || h == "--" ? "09" : h;
        var mm = string.IsNullOrEmpty(m) || m == "--" ? "00" : m;
        return $"{hh}:{mm}";
    }

    private void PlannedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingTime && Planned.SelectedDate == null)
        {
            syncingTime = true;
            SetTime(StartHour, StartMinute, null);
            syncingTime = false;
        }
        UpdateAnchorDate();
    }

    private void DueDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingTime && Due.SelectedDate == null)
        {
            syncingTime = true;
            SetTime(DueHour, DueMinute, null);
            syncingTime = false;
        }
        UpdateAnchorDate();
    }

    private void UpdateAnchorDate()
    {
        if (rule == null && Start != null)
            Start.SelectedDate = Planned.SelectedDate ?? Due.SelectedDate ?? DateTime.Today;
    }

    private void StartHourChanged(object sender, SelectionChangedEventArgs e) =>
        OnTimePartChanged(StartHour, StartMinute, Planned, isHour: true, () => DateTime.Today);

    private void StartMinuteChanged(object sender, SelectionChangedEventArgs e) =>
        OnTimePartChanged(StartHour, StartMinute, Planned, isHour: false, () => DateTime.Today);

    private void DueHourChanged(object sender, SelectionChangedEventArgs e) =>
        OnTimePartChanged(DueHour, DueMinute, Due, isHour: true, () => Planned.SelectedDate ?? DateTime.Today);

    private void DueMinuteChanged(object sender, SelectionChangedEventArgs e) =>
        OnTimePartChanged(DueHour, DueMinute, Due, isHour: false, () => Planned.SelectedDate ?? DateTime.Today);

    private void OnTimePartChanged(ComboBox hourBox, ComboBox minuteBox, DatePicker datePicker, bool isHour, Func<DateTime> defaultDate)
    {
        if (syncingTime || loading) return;
        syncingTime = true;
        try
        {
            var h = hourBox.SelectedItem as string ?? "--";
            var m = minuteBox.SelectedItem as string ?? "--";
            if (isHour)
            {
                if (h == "--") minuteBox.SelectedItem = "--";
                else if (m == "--") minuteBox.SelectedItem = "00";
            }
            else
            {
                if (m == "--") hourBox.SelectedItem = "--";
                else if (h == "--") hourBox.SelectedItem = "09";
            }
            if ((hourBox.SelectedItem as string ?? "--") != "--" && datePicker.SelectedDate == null)
                datePicker.SelectedDate = defaultDate();
        }
        finally { syncingTime = false; }
    }

    private void RepeatModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RepeatDetailsPanel == null || RepeatUnit == null) return;
        var mode = RepeatMode.SelectedValue as string ?? "NONE";
        RepeatDetailsPanel.Visibility = mode == "NONE" ? Visibility.Collapsed : Visibility.Visible;
        RepeatUnit.Text = mode switch
        {
            "WEEKLY" => "周",
            "MONTHLY" => "月",
            "YEARLY" => "年",
            _ => "天"
        };
    }

    private TaskApi api = null!;
    private TaskRow? current;
    private Targets targets = new([], []);
    private readonly ObservableCollection<CheckRow> checks = new();
    private RuleData? rule;
    private ProjectLabels? projectLabels;
    private bool loading;
    private bool singleTask;
    private string filter = "";
    private int selection;
    private int projectSelection;
    public event EventHandler? Changed;
    public int TaskCount => Rows.Items.Count;

    public TaskWorkspace()
    {
        InitializeComponent();
        StartHour.ItemsSource = HourChoices;
        StartMinute.ItemsSource = MinuteChoices;
        DueHour.ItemsSource = HourChoices;
        DueMinute.ItemsSource = MinuteChoices;
        SetTime(StartHour, StartMinute, null);
        SetTime(DueHour, DueMinute, null);
        RepeatMode.SelectedValue = "NONE";
        Checks.ItemsSource = checks;
        IsEnabled = false;
    }

    public async Task ConnectAsync(HttpClient http, Guid? projectId = null, Guid? tagId = null)
    {
        api = new(http);
        filter = projectId.HasValue ? $"?projectId={projectId}" + (tagId.HasValue ? $"&tagId={tagId}" : "") : "";
        await Run(() => Reload(null));
    }

    internal async Task OpenAsync(HttpClient http, Guid? projectId, Guid? taskId, DateTime? planned, bool someday)
    {
        singleTask = true;
        MinWidth = 460;
        TaskTools.Visibility = TaskList.Visibility = Visibility.Collapsed;
        api = new(http);
        filter = projectId.HasValue ? $"?projectId={projectId}" : "";
        await Reload(taskId);
        if (taskId != null && current?.Id != taskId)
            throw new InvalidOperationException("该待办事项已移动或删除，请刷新。");
        if (taskId == null)
        {
            await Act("new");
            Planned.SelectedDate = someday ? null : planned;
            Someday.IsChecked = someday;
            SyncTimeMode(userInitiated: false);
        }
        IsEnabled = true;
    }

    private async Task Run(Func<Task> action)
    {
        IsEnabled = false;
        Feedback.Text = "";
        try { await action(); }
        catch (Exception e) { Feedback.Text = e.Message; }
        finally { IsEnabled = true; }
    }

    private async Task Reload(Guid? focus)
    {
        var rows = (await api.Read<TaskPage<TaskRow>>("tasks" + filter)).Items;
        var labels = (await api.Read<TaskPage<TagRow>>("tags")).Items;
        targets = await api.Read<Targets>("tasks/targets");
        loading = true;
        try
        {
            var categories = await api.Read<TaskPage<CategoryChoice>>("schedule-categories");
            CategoryBox.ItemsSource = categories.Items.Prepend(new CategoryChoice(null, "无分类"));
            Project.ItemsSource = targets.Projects.Prepend(new TaskTarget(null, "无项目", null, null));
            Labels.ItemsSource = Assigned.ItemsSource = ProjectLabelsList.ItemsSource = labels;
            CountLabel.Text = $"{(filter == "" ? "全部待办事项" : filter == "?inbox=true" ? "收件箱" : "项目待办事项")} · {rows.Length}";
            Rows.ItemsSource = rows;
            Rows.SelectedItem = rows.FirstOrDefault(x => x.Id == focus) ?? rows.FirstOrDefault();
        }
        finally { loading = false; }
        await Edit(Rows.SelectedItem as TaskRow);
    }

    private async void SelectTask(object sender, SelectionChangedEventArgs e)
    {
        if (!loading) await Run(() => Edit(Rows.SelectedItem as TaskRow));
    }

    private static void SelectTags(ListBox box, Guid[] ids)
    {
        box.UnselectAll();
        foreach (TagRow tag in box.Items)
            if (ids.Contains(tag.Id)) box.SelectedItems.Add(tag);
    }

    private async Task Edit(TaskRow? row)
    {
        var stamp = ++selection;
        current = row;
        TaskTitle.Text = row?.Title ?? "";
        Note.Text = row?.Note ?? "";
        syncingTime = true;
        Planned.SelectedDate = row?.PlannedDate?.ToDateTime(TimeOnly.MinValue);
        Due.SelectedDate = row?.DueDate?.ToDateTime(TimeOnly.MinValue);
        SetTime(StartHour, StartMinute, row?.StartTime);
        SetTime(DueHour, DueMinute, row?.DueTime);
        AllDay.IsChecked = row?.IsAllDay == true && row?.IsSomeday != true;
        Someday.IsChecked = row?.IsSomeday == true;
        syncingTime = false;
        SyncTimeMode(userInitiated: false);
        CategoryBox.SelectedIndex = 0;
        if (row?.CategoryId != null) CategoryBox.SelectedValue = row.CategoryId;
        Toggle.Content = row?.CompletedAt == null ? "完成" : "撤销完成";
        SelectTags(Assigned, row?.Tags ?? []);
        checks.Clear();
        foreach (var c in row?.Checklist ?? [])
            checks.Add(new CheckRow { Id = c.Id, Content = c.Content, IsChecked = c.IsChecked });
        loading = true;
        Project.SelectedIndex = 0;
        if (row?.ProjectId != null) Project.SelectedValue = row.ProjectId;
        else if (row == null && filter.StartsWith("?projectId=") &&
            Guid.TryParse(filter.Split('&')[0]["?projectId=".Length..], out var target))
            Project.SelectedValue = target;
        loading = false;
        rule = null;
        var projectTask = UpdateProject(row?.HeadingId);
        RepeatMode.SelectedValue = "NONE";
        Interval.Text = "1";
        Start.SelectedDate = Planned.SelectedDate ?? Due.SelectedDate ?? DateTime.Today;
        End.SelectedDate = null;
        await projectTask;
        if (row?.HasRecurrence == true)
        {
            var data = await api.Read<RuleResponse>($"tasks/{row.Id}/recurrence");
            if (stamp != selection || data.Rule == null) return;
            rule = data.Rule;
            RepeatMode.SelectedValue = rule.Active ? rule.Frequency : "NONE";
            Interval.Text = rule.IntervalCount.ToString();
            Start.SelectedDate = rule.StartDate.ToDateTime(TimeOnly.MinValue);
            End.SelectedDate = rule.EndDate?.ToDateTime(TimeOnly.MinValue);
        }
    }

    private async void ProjectChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!loading && api != null) await Run(() => UpdateProject(null));
    }

    private async Task UpdateProject(Guid? selected)
    {
        var stamp = ++projectSelection;
        var id = Project.SelectedValue as Guid?;
        var options = targets.Headings.Where(x => x.ProjectId == id);
        if (selected != null && !options.Any(x => x.Id == selected))
            options = options.Append(new TaskTarget(selected, "原分组（已归档）", id, null));
        Heading.ItemsSource = options.Prepend(new TaskTarget(null, "不分组", null, null));
        Heading.SelectedIndex = 0;
        if (selected != null) Heading.SelectedValue = selected;
        ProjectLabelsList.UnselectAll();
        projectLabels = null;
        if (id == null) return;
        var data = await api.Read<ProjectLabels>($"projects/{id}/tags");
        if (stamp != projectSelection) return;
        projectLabels = data;
        SelectTags(ProjectLabelsList, data.TagIds);
    }

    private void LabelChanged(object sender, SelectionChangedEventArgs e) =>
        LabelName.Text = (Labels.SelectedItem as TagRow)?.Name ?? "";

    private async void QuickKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await Run(() => Act("quick"));
    }

    private async void ActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key }) await Run(() => Act(key));
    }

    private static Guid[] Selected(ListBox box) => box.SelectedItems.Cast<TagRow>().Select(t => t.Id).ToArray();
    private static DateOnly? Date(DatePicker p) => p.SelectedDate is DateTime d ? DateOnly.FromDateTime(d) : null;
    private static bool Confirm(string message) => MessageBox.Show(message, "Dayline",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task Act(string key)
    {
        Guid? focus = current?.Id;
        var path = $"tasks/{focus}";
        switch (key)
        {
            case "new":
                loading = true;
                Rows.SelectedIndex = -1;
                loading = false;
                await Edit(null);
                TaskTitle.Focus();
                return;
            case "all": filter = ""; break;
            case "inbox": filter = "?inbox=true"; break;
            case "projects":
                var window = new ProjectWindow(api) { Owner = Window.GetWindow(this) };
                window.ShowDialog();
                if (window.OpenProject is Guid target) filter = $"?projectId={target}";
                else filter = "";
                break;
            case "refresh": break;
            case "clearStart":
                syncingTime = true;
                Planned.SelectedDate = null;
                SetTime(StartHour, StartMinute, null);
                syncingTime = false;
                UpdateAnchorDate();
                return;
            case "clearDue":
                syncingTime = true;
                Due.SelectedDate = null;
                SetTime(DueHour, DueMinute, null);
                syncingTime = false;
                UpdateAnchorDate();
                return;
            case "parseDate":
                await ParseNaturalDate();
                return;
            case "quick":
                focus = (await api.Send<TaskRow>(HttpMethod.Post, "tasks", new { title = Quick.Text })).Id;
                Quick.Clear();
                filter = "?inbox=true";
                break;
            case "saveChecks":
            case "save":
                Checks.CommitEdit();
                Checks.CommitEdit(DataGridEditingUnit.Row, true);
                var repeatMode = RepeatMode.SelectedValue as string ?? "NONE";
                var repeat = repeatMode != "NONE";
                var n = 1;
                if (repeat && (!int.TryParse(Interval.Text, out n) || n <= 0 ||
                    Date(Start) == null || Date(End) < Date(Start)))
                    throw new InvalidOperationException("请检查重复间隔、首期和结束日期");
                if (Project.SelectedIndex < 0 || Heading.SelectedIndex < 0)
                    throw new InvalidOperationException("请重新选择有效项目和分组");
                var isSomeday = Someday.IsChecked == true;
                var isAllDay = !isSomeday && AllDay.IsChecked == true;
                var plannedDate = isSomeday ? null : Date(Planned);
                var dueDate = isSomeday ? null : Date(Due);
                if (isAllDay && plannedDate > dueDate) dueDate = null;
                var startClock = isAllDay || isSomeday ? null : ReadTime(StartHour, StartMinute);
                var dueClock = isAllDay || isSomeday ? null : ReadTime(DueHour, DueMinute);
                var body = new
                {
                    title = TaskTitle.Text, note = Note.Text, projectId = Project.SelectedValue,
                    headingId = Heading.SelectedValue, plannedDate, dueDate,
                    startTime = startClock,
                    dueTime = dueClock,
                    isAllDay, categoryId = CategoryBox.SelectedValue,
                    checklist = checks,
                    isSomeday, tagIds = Selected(Assigned)
                };
                if (current is { StartTime: not null, DueTime: not null } &&
                    (body.isAllDay || body.isSomeday || string.IsNullOrWhiteSpace(body.startTime) || string.IsNullOrWhiteSpace(body.dueTime)))
                {
                    var pending = await api.Read<TaskPage<JsonElement>>($"personal-schedules/{current.Id}/reminders");
                    if (pending.Items.Length > 0 && !Confirm($"移除时间或改为全天/待定会取消 {pending.Items.Length} 个待发送的提醒，继续保存？"))
                        return;
                }
                current = current == null ? await api.Send<TaskRow>(HttpMethod.Post, "tasks", body)
                    : await api.Send<TaskRow>(HttpMethod.Patch, path, body, current.Version);
                focus = current.Id;
                if (repeat)
                {
                    if (rule == null || !rule.Active || n != rule.IntervalCount ||
                        Date(Start) != rule.StartDate || Date(End) != rule.EndDate || repeatMode != rule.Frequency)
                        await api.Send<RuleResponse>(HttpMethod.Put, $"tasks/{focus}/recurrence", new
                        {
                            frequency = repeatMode, intervalCount = n, startDate = Date(Start),
                            endDate = Date(End), active = true
                        }, rule?.Version);
                }
                else if (rule is { Active: true })
                {
                    await api.Send<RuleResponse>(HttpMethod.Put, $"tasks/{focus}/recurrence", new
                    {
                        frequency = rule.Frequency, intervalCount = rule.IntervalCount,
                        startDate = rule.StartDate, endDate = rule.EndDate, active = false
                    }, rule.Version);
                }
                filter = singleTask ? "" : filter;
                break;
            case "addLabel":
                await api.Send<TagRow>(HttpMethod.Post, "tags", new { name = LabelName.Text });
                break;
            case "rename": case "removeLabel":
                if (Labels.SelectedItem is not TagRow label) throw new InvalidOperationException("请选择标签");
                if (key == "rename")
                    await api.Send<TagRow>(HttpMethod.Patch, $"tags/{label.Id}", new { name = LabelName.Text }, label.Version);
                else if (Confirm($"删除「{label.Name}」并解除待办事项和项目的标签关联？"))
                    await api.Send<object>(HttpMethod.Delete, $"tags/{label.Id}", version: label.Version);
                else return;
                break;
            case "projectLabels":
                if (projectLabels == null) throw new InvalidOperationException("请在待办事项详情选择项目");
                await api.Send<ProjectLabels>(HttpMethod.Put, $"projects/{Project.SelectedValue}/tags",
                    new { tagIds = Selected(ProjectLabelsList) }, projectLabels.Version);
                break;
            case "removeCheck": case "up": case "down":
                int i = Checks.SelectedIndex;
                if (i < 0 || i >= checks.Count) return;
                if (key == "removeCheck") checks.RemoveAt(i);
                else checks.Move(i, Math.Clamp(i + (key == "up" ? -1 : 1), 0, checks.Count - 1));
                return;
            default:
                if (current == null) throw new InvalidOperationException("请先选择或保存待办事项");
                switch (key)
                {
                    case "complete":
                        await api.Send<JsonElement>(HttpMethod.Put, path + "/completion", new { completed = current.CompletedAt == null });
                        break;
                    case "delete":
                        if (!Confirm($"删除「{current.Title}」及其清单？若为重复源待办事项，也将停用规则。")) return;
                        await api.Send<object>(HttpMethod.Delete, path, version: current.Version);
                        break;
                    default: return;
                }
                break;
        }
        if (singleTask && key == "delete")
        {
            Window.GetWindow(this)?.Close();
            return;
        }
        if (singleTask && key is ("save" or "saveChecks" or "rule"))
        {
            filter = "";
            Feedback.Text = "待办事项已保存。";
        }
        if (key is not ("all" or "inbox" or "refresh")) Changed?.Invoke(this, EventArgs.Empty);
        if (singleTask && current == null && key == "projectLabels")
        {
            await UpdateProject(Heading.SelectedValue as Guid?);
            Feedback.Text = "项目标签已保存。";
            return;
        }
        if (key is ("addLabel" or "rename" or "removeLabel"))
        {
            var selectedTags = Selected(Assigned);
            var projectTags = Selected(ProjectLabelsList);
            var tags = (await api.Read<TaskPage<TagRow>>("tags")).Items;
            Labels.ItemsSource = Assigned.ItemsSource = ProjectLabelsList.ItemsSource = tags;
            SelectTags(Assigned, selectedTags);
            SelectTags(ProjectLabelsList, projectTags);
            return;
        }
        await Reload(focus);
    }

    /// <summary>
    /// UC28：自然语言日期解析（POST /api/v1/dates/parse）。
    /// RESOLVED → 回填开始日期并显示解释；AMBIGUOUS → 列出候选日期供用户选择；UNRECOGNIZED → 提示改用日历。
    /// 解析不写任何业务记录，用户确认（回填）后才在保存待办事项时写入。
    /// </summary>
    private async Task ParseNaturalDate()
    {
        var text = NaturalDate.Text.Trim();
        if (text.Length == 0) { DateHint.Text = "请输入日期表达，或直接使用日历选择。"; return; }

        var result = await api.Send<DateParseResponse>(HttpMethod.Post, "dates/parse",
            new { text, refDate = DateTime.Today.ToString("yyyy-MM-dd"), timeZone = "Asia/Shanghai" });

        if (result.Status == "RESOLVED" && result.ResolvedDate is string resolved)
        {
            Planned.SelectedDate = DateTime.Parse(resolved);
            DateHint.Text = $"已解析：{result.DisplayText}（{result.Message}）";
            return;
        }
        if (result.Status == "AMBIGUOUS" && result.Candidates.Length > 0)
        {
            var choice = MessageBox.Show(
                "日期有歧义，请选择：\n\n" + string.Join("\n", result.Candidates.Select((c, i) => $"{i + 1}. {c.Label}")) +
                "\n\n选「是」使用第一个候选，选「否」改用日历。",
                "Dayline 日期解析", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Yes)
            {
                Planned.SelectedDate = DateTime.Parse(result.Candidates[0].Date);
                DateHint.Text = $"已选择：{result.Candidates[0].Label}";
            }
            return;
        }
        DateHint.Text = "无法识别该日期，请重新输入或使用日历选择。";
    }
}
