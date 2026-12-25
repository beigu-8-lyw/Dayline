using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Dayline.Client;

public partial class MainWindow
{
    private Guid? tag;

    private sealed record SmartViewSnapshot(Guid[] TaskIds, int OverdueCount, int DueSoonCount, int InboxCount);

    private static readonly (string Name, string Path)[] SmartViewList =
    {
        ("今天", "today"), ("即将到来", "upcoming"), ("截止", "deadlines"), ("收件箱", "inbox"),
        ("随时", "anytime"), ("某天", "someday"), ("日志簿", "logbook")
    };

    private Dictionary<string, SmartViewSnapshot> viewSnapshots = new();

    /// <summary>UC25/UC26/UC30：客户端智能视图改由服务端 GET /api/v1/views/{view} 计算。</summary>
    private async Task<Dictionary<string, SmartViewSnapshot>> LoadSmartViews()
    {
        var calls = SmartViewList.Select(async v => (v.Name, Json: await api.Read<JsonElement>("views/" + v.Path)));
        var results = await Task.WhenAll(calls);
        return results.ToDictionary(r => r.Name, r => ParseSmartView(r.Json));
    }

    private static SmartViewSnapshot ParseSmartView(JsonElement json)
    {
        var ids = new List<Guid>();
        if (json.TryGetProperty("tasks", out var tasks) && tasks.ValueKind == JsonValueKind.Array)
            ids.AddRange(tasks.EnumerateArray().Select(t => t.GetProperty("id").GetGuid()));
        if (json.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var i in items.EnumerateArray())
            {
                if (i.TryGetProperty("type", out var ty) && ty.GetString() != "task") continue; // logbook 的项目条目
                ids.Add(i.GetProperty("id").GetGuid());
            }
        }
        if (json.TryGetProperty("buckets", out var buckets) && buckets.ValueKind == JsonValueKind.Array)
        {
            foreach (var b in buckets.EnumerateArray())
            foreach (var i in b.GetProperty("items").EnumerateArray())
            {
                if (i.TryGetProperty("type", out _)) continue;      // recurrence-preview
                if (i.TryGetProperty("startAt", out _)) continue;   // 个人日程
                ids.Add(i.GetProperty("id").GetGuid());
            }
        }
        int Int(string name) => json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        return new SmartViewSnapshot(ids.Distinct().ToArray(), Int("overdueCount"), Int("dueSoonCount"), Int("inboxCount"));
    }

    private IEnumerable<TaskRow> Filter(string view)
    {
        if (viewSnapshots.TryGetValue(view, out var snapshot))
            return tasks.Where(t => snapshot.TaskIds.Contains(t.Id));
        var today = DateOnly.FromDateTime(Today);
        return tasks.Where(t => view switch
        {
            "项目" => t.ProjectId == project,
            "日志簿" => t.CompletedAt != null,
            _ when t.CompletedAt != null => false,
            "某天" => t.IsSomeday,
            _ when t.IsSomeday => false,
            "收件箱" => t.ProjectId == null,
            "今天" => t.PlannedDate <= today || t.DueDate <= today,
            "即将到来" => t.PlannedDate > today || t.DueDate > today,
            _ => true
        });
    }

    private async Task TaskPageView()
    {
        if (page == "搜索") { await SearchPageView(); return; }
        var rows = Filter(page).ToArray();
        var labels = (await api.Read<TaskPage<TagRow>>("tags")).Items;
        var available = labels.Where(l => rows.Any(r => r.Tags.Contains(l.Id))).ToArray();
        if (!available.Any(l => l.Id == tag)) tag = null;
        var tabs = new WrapPanel { Margin = new Thickness(0,8,0,0) };
        void Tab(string name, Guid? id)
        {
            var b = ActionButton(name, () => { tag = id; return Render(); });
            b.Background = Ink(tag == id ? "#E0E5EA" : "#FFFFFF");
            b.Foreground = Ink(tag == id ? "#343A41" : "#717982");
            b.Padding = new Thickness(11,3,11,3);
            b.Margin = new Thickness(0,0,6,0);
            b.FontSize = 13;
            tabs.Children.Add(b);
        }
        Tab("全部", null);
        foreach (var l in available) Tab(l.Name, l.Id);
        var more = ActionButton("•••", () => EditTask(null));
        more.ToolTip = "打开任务编辑器";
        more.Foreground = Ink("#9BA1AA");
        tabs.Children.Add(more);
        Body.Children.Add(tabs);
        if (tag is Guid selected) rows = rows.Where(t => t.Tags.Contains(selected)).ToArray();
        Subtitle.Text = $"{Today:M月d日 dddd}    ·    {rows.Length} 项任务";
        if (page == "今天")
        {
            var agenda = await Schedules(Today);
            if (agenda.Length > 0)
            {
                Section("今日日程");
                foreach (var item in agenda) ScheduleLine(item);
            }
        }

        void Group(string title, IEnumerable<TaskRow> items)
        {
            Section(title);
            foreach (var item in items) TaskLine(item, labels);
        }
        if (project != null)
        {
            var detail = await api.Read<ProjectDetail>($"projects/{project}");
            if (detail.Total > 0)
            {
                var progress = (double)detail.Completed / detail.Total;
                ProgressRing.Visibility = Visibility.Visible;
                Symbol.Visibility = Visibility.Collapsed;
                var angle = 2 * Math.PI * progress;
                ProgressFill.Data = progress switch
                {
                    0 => null,
                    1 => new System.Windows.Media.EllipseGeometry(new Point(12, 12), 8, 8),
                    _ => System.Windows.Media.Geometry.Parse(FormattableString.Invariant(
                        $"M12,12 L12,4 A8,8 0 {(progress > 0.5 ? 1 : 0)} 1 {12 + 8 * Math.Sin(angle)},{12 - 8 * Math.Cos(angle)} Z"))
                };
            }
            Subtitle.Text = $"{detail.Project.Goal}    {detail.Completed} / {detail.Total} 已完成".Trim();
            foreach (var h in detail.Headings.Where(h => !h.Archived))
                Group(h.Title, rows.Where(r => r.HeadingId == h.Id));
            var rest = rows.Where(t => !detail.Headings.Any(h => !h.Archived && t.HeadingId == h.Id)).ToArray();
            if (rest.Length > 0) Group("未分组", rest);
        }
        else if (page == "即将到来")
        {
            var today = DateOnly.FromDateTime(Today);
            foreach (var g in rows.GroupBy(t => t.PlannedDate > today && !(t.DueDate > today && t.DueDate < t.PlannedDate)
                         ? t.PlannedDate : t.DueDate).OrderBy(g => g.Key))
                Group($"{g.Key:M月d日 dddd}", g);
        }
        else if (page == "截止")
        {
            var today = DateOnly.FromDateTime(Today);
            var overdue = rows.Where(t => t.DueDate < today).OrderBy(t => t.DueDate).ToArray();
            if (overdue.Length > 0) Group($"已逾期（{overdue.Length}）", overdue);
            var upcomingDue = rows.Where(t => t.DueDate >= today).OrderBy(t => t.DueDate).ToArray();
            if (upcomingDue.Length > 0) Group($"即将到期（{upcomingDue.Length}）", upcomingDue);
        }
        else if (page == "日志簿")
        {
            foreach (var g in rows.OrderByDescending(t => t.CompletedAt).GroupBy(t => Local(t.CompletedAt!.Value).Date))
                Group($"{g.Key:yyyy年M月d日}", g);
        }
        else
        {
            foreach (var g in rows.GroupBy(t => t.ProjectId))
                Group(index.Projects.FirstOrDefault(p => p.Id == g.Key)?.Title ?? "个人任务", g);
        }
        if (rows.Length == 0)
        {
            Section("任务");
            Line(Text(page == "搜索" ? "没有匹配的任务" : "这里还没有任务", "#808995"),
                ActionButton("＋ 新建任务", () => EditTask(null)));
        }
    }

    private void TaskLine(TaskRow item, TagRow[] labels)
    {
        var row = new DockPanel { Margin = new Thickness(0,1,0,1) };
        var toggle = new CheckBox { IsChecked = item.CompletedAt != null, VerticalAlignment = VerticalAlignment.Center,
            ToolTip = item.CompletedAt == null ? "完成任务" : "撤销完成" };
        toggle.Click += async (_, _) =>
        {
            toggle.IsChecked = item.CompletedAt != null;
            await Run(async () =>
            {
                await api.Send<object>(HttpMethod.Put, $"tasks/{item.Id}/completion", new { completed = item.CompletedAt == null });
                await Render();
            });
        };
        row.Children.Add(toggle);
        var content = new WrapPanel();
        if ((item.DueDate ?? item.PlannedDate) is DateOnly date)
        {
            var late = item.CompletedAt == null && date < DateOnly.FromDateTime(Today);
            content.Children.Add(new Border { Background = Ink(late ? "#FFEBEF" : "#EEF0F3"), CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5,1,5,1), Margin = new Thickness(0,0,7,0),
                Child = Text(date.ToString("M月d日"), late ? "#C13E54" : "#69717C", 12) });
        }
        var title = Text(item.Title);
        if (item.CompletedAt != null) { title.TextDecorations = TextDecorations.Strikethrough; title.Foreground = Ink("#89919A"); }
        content.Children.Add(title);
        if (item.HasRecurrence) content.Children.Add(Text("  ↻", "#6C89AB"));
        if (!string.IsNullOrWhiteSpace(item.Note)) content.Children.Add(Text("  ▤", "#909AA6"));
        if (item.Checklist.Length > 0) content.Children.Add(Text($"  {item.Checklist.Count(c => c.IsChecked)}/{item.Checklist.Length}", "#808995", 12));
        foreach (var label in labels.Where(l => item.Tags.Contains(l.Id)))
            content.Children.Add(new Border { Child = Text(label.Name, "#737F8A", 11), CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1), BorderBrush = Ink("#DADEE4"), Margin = new Thickness(8,0,0,0), Padding = new Thickness(6,0,6,0) });
        var open = ActionButton(content, () => EditTask(item));
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.ToolTip = item.Note;
        row.Children.Add(open);
        Body.Children.Add(row);
    }


    private static string HitLabel(string type) => type switch
    {
        "task" => "任务", "project" => "项目", "heading" => "分组", "tag" => "标签", _ => type
    };

    /// <summary>UC27：搜索页接入服务端 GET /api/v1/search（快捷词路由 + 本人资源命中）。</summary>
    private async Task SearchPageView()
    {
        Symbol.Text = "\uE721";
        Symbol.Foreground = Ink("#1476EF");
        Caption.Text = "搜索任务";
        var field = new TextBox { Text = query, MinWidth = 280, ToolTip = "搜索标题、备注、项目与标签；支持「明天」「截止日期」「重复」" };
        async Task Search() { query = field.Text.Trim(); tag = null; await Render(); }
        field.KeyDown += async (_, args) => { if (args.Key == Key.Enter) await Run(Search); };
        Line(field, ActionButton("搜索", Search));
        field.Focus();
        field.CaretIndex = query.Length;
        if (query.Length == 0)
        {
            Line(Text("输入关键词搜索本人任务、项目、分组与标签；「明天」「截止日期」「重复」可直达对应视图。", "#808995"));
            return;
        }

        var result = await api.Read<SearchResponse>("search?q=" + Uri.EscapeDataString(query));
        var labels = (await api.Read<TaskPage<TagRow>>("tags")).Items;

        if (result.Kind == "SHORTCUT")
        {
            if (result.TargetView == "upcoming") { await Navigate("即将到来"); return; }
            if (result.TargetView == "deadlines") { await Navigate("截止"); return; }
            if (result.TargetView == "recurring")
            {
                var hits = result.Items ?? [];
                var rows = hits.Select(h => tasks.FirstOrDefault(t => t.Id == h.Id))
                    .Where(t => t != null).Cast<TaskRow>().ToArray();
                Subtitle.Text = $"重复任务    ·    {rows.Length} 项";
                Section("重复任务");
                if (rows.Length == 0) Line(Text("没有启用中的重复任务", "#808995"));
                foreach (var item in rows) TaskLine(item, labels);
                return;
            }
        }

        var items = result.Items ?? [];
        Subtitle.Text = $"搜索结果    ·    {items.Length} 项";
        Section("搜索结果");
        if (items.Length == 0) Line(Text("没有匹配的结果", "#808995"));
        foreach (var hit in items)
        {
            if (hit.Type == "task" && tasks.FirstOrDefault(t => t.Id == hit.Id) is { } row)
                TaskLine(row, labels);
            else if (hit.Type == "project")
                Line(ActionButton($"{hit.Title}（个人项目）", () => Navigate("项目", hit.Id)));
            else
                Line(Text($"{HitLabel(hit.Type)}  {hit.Title}", "#52627A"));
        }
    }

    private async Task EditTask(TaskRow? item)
    {
        var workspace = new TaskWorkspace();
        await workspace.OpenAsync(http, item?.ProjectId ?? project, item?.Id,
            page == "今天" ? Today : page == "即将到来" ? Today.AddDays(1) : null, page == "某天");
        if (!IsVisible) return;
        new Window { Owner = this, Title = item == null ? "新建任务" : "任务详情", Content = workspace, Width = 575, Height = 680,
            MinWidth = 500, MinHeight = 540, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog();
        await Render();
    }
}
