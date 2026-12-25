using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Dayline.Client;

public partial class TaskWorkspace : UserControl
{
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
            throw new InvalidOperationException("该任务已移动或删除，请刷新。");
        if (taskId == null)
        {
            await Act("new");
            Planned.SelectedDate = planned;
            Someday.IsChecked = someday;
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
            Project.ItemsSource = targets.Projects.Prepend(new TaskTarget(null, "无项目", null, null));
            Labels.ItemsSource = Assigned.ItemsSource = ProjectLabelsList.ItemsSource = labels;
            CountLabel.Text = $"{(filter == "" ? "全部任务" : filter == "?inbox=true" ? "收件箱" : "项目任务")} · {rows.Length}";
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
        Planned.SelectedDate = row?.PlannedDate?.ToDateTime(TimeOnly.MinValue);
        Due.SelectedDate = row?.DueDate?.ToDateTime(TimeOnly.MinValue);
        Someday.IsChecked = row?.IsSomeday == true;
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
        Active.IsChecked = false;
        Frequency.SelectedIndex = 0;
        Interval.Text = "1";
        Start.SelectedDate = Planned.SelectedDate ?? DateTime.Today;
        End.SelectedDate = null;
        await projectTask;
        if (row?.HasRecurrence == true)
        {
            var data = await api.Read<RuleResponse>($"tasks/{row.Id}/recurrence");
            if (stamp != selection || data.Rule == null) return;
            rule = data.Rule;
            Active.IsChecked = rule.Active;
            Frequency.SelectedValue = rule.Frequency;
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
            case "parseDate":
                await ParseNaturalDate();
                return;
            case "quick":
                focus = (await api.Send<TaskRow>(HttpMethod.Post, "tasks", new { title = Quick.Text })).Id;
                Quick.Clear();
                filter = "?inbox=true";
                break;
            case "save":
                if (Project.SelectedIndex < 0 || Heading.SelectedIndex < 0)
                    throw new InvalidOperationException("请重新选择有效项目和分组");
                var body = new
                {
                    title = TaskTitle.Text, note = Note.Text, projectId = Project.SelectedValue,
                    headingId = Heading.SelectedValue, plannedDate = Date(Planned), dueDate = Date(Due),
                    isSomeday = Someday.IsChecked == true, tagIds = Selected(Assigned)
                };
                focus = (current == null ? await api.Send<TaskRow>(HttpMethod.Post, "tasks", body)
                    : await api.Send<TaskRow>(HttpMethod.Patch, path, body, current.Version)).Id;
                break;
            case "addLabel":
                await api.Send<TagRow>(HttpMethod.Post, "tags", new { name = LabelName.Text });
                break;
            case "rename": case "removeLabel":
                if (Labels.SelectedItem is not TagRow label) throw new InvalidOperationException("请选择标签");
                if (key == "rename")
                    await api.Send<TagRow>(HttpMethod.Patch, $"tags/{label.Id}", new { name = LabelName.Text }, label.Version);
                else if (Confirm($"删除「{label.Name}」并解除任务和项目的标签关联？"))
                    await api.Send<object>(HttpMethod.Delete, $"tags/{label.Id}", version: label.Version);
                else return;
                break;
            case "projectLabels":
                if (projectLabels == null) throw new InvalidOperationException("请在任务详情选择项目");
                await api.Send<ProjectLabels>(HttpMethod.Put, $"projects/{Project.SelectedValue}/tags",
                    new { tagIds = Selected(ProjectLabelsList) }, projectLabels.Version);
                break;
            default:
                if (current == null) throw new InvalidOperationException("请先选择或保存任务");
                switch (key)
                {
                    case "complete":
                        await api.Send<JsonElement>(HttpMethod.Put, path + "/completion", new { completed = current.CompletedAt == null });
                        break;
                    case "delete":
                        if (!Confirm($"删除「{current.Title}」及其清单？若为重复源任务，也将停用规则。")) return;
                        await api.Send<object>(HttpMethod.Delete, path, version: current.Version);
                        break;
                    case "saveChecks":
                        Checks.CommitEdit();
                        Checks.CommitEdit(DataGridEditingUnit.Row, true);
                        await api.Send<TaskRow>(HttpMethod.Put, path + "/checklist", new { items = checks }, current.Version);
                        break;
                    case "removeCheck": case "up": case "down":
                        int i = Checks.SelectedIndex;
                        if (i < 0 || i >= checks.Count) return;
                        if (key == "removeCheck") checks.RemoveAt(i);
                        else checks.Move(i, Math.Clamp(i + (key == "up" ? -1 : 1), 0, checks.Count - 1));
                        return;
                    case "rule":
                        if (!int.TryParse(Interval.Text, out int n) || n <= 0) throw new InvalidOperationException("请输入正整数间隔");
                        await api.Send<RuleResponse>(HttpMethod.Put, path + "/recurrence", new
                        {
                            frequency = Frequency.SelectedValue, intervalCount = n, startDate = Date(Start),
                            endDate = Date(End), active = Active.IsChecked == true
                        }, rule?.Version);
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
        if (singleTask && key == "save")
        {
            filter = "";
            Feedback.Text = "任务已保存。可以继续设置清单和重复计划。";
        }
        if (key is not ("all" or "inbox" or "refresh")) Changed?.Invoke(this, EventArgs.Empty);
        if (singleTask && current == null && key == "projectLabels")
        {
            await UpdateProject(Heading.SelectedValue as Guid?);
            Feedback.Text = "项目标签已保存。";
            return;
        }
        if (singleTask && current == null && key is ("addLabel" or "rename" or "removeLabel"))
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
    /// RESOLVED → 回填计划日期并显示解释；AMBIGUOUS → 列出候选日期供用户选择；UNRECOGNIZED → 提示改用日历。
    /// 解析不写任何业务记录，用户确认（回填）后才在保存任务时写入。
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
