using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Dayline.Client;

public partial class MainWindow
{
    private Guid? tag;

    private sealed record SmartViewSnapshot(Guid[] TaskIds, int OverdueCount, int DueSoonCount, int InboxCount);

    private static readonly (string Name, string Path)[] SmartViewList =
    {
        ("今天", "today"), ("即将到来", "upcoming"), ("截止", "deadlines"), ("收件箱", "inbox"),
        ("随时", "anytime"), ("待定", "someday"), ("日志簿", "logbook")
    };

    private Dictionary<string, SmartViewSnapshot> viewSnapshots = new();

    /// <summary>UC25/UC26/UC30：客户端智能视图由本机 GET /api/v1/views/{view} 计算。</summary>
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
            "待办事项" => t.CompletedAt == null,
            "项目" => t.ProjectId == project,
            "日志簿" => t.CompletedAt != null,
            _ when t.CompletedAt != null => false,
            "待定" => t.IsSomeday,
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
        var tabs = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        void Tab(string name, Guid? id)
        {
            var active = tag == id;
            var b = ActionButton(name, () => { tag = id; return Render(); }, "CapsuleFilterButton");
            b.Background = Ink(active ? AccentBlueSoft : SurfaceSidebar);
            b.Foreground = Ink(active ? AccentBlue : InkSecondary);
            if (active) b.FontWeight = FontWeights.SemiBold;
            b.Margin = new Thickness(0, 0, 6, 4);
            tabs.Children.Add(b);
        }
        Tab("全部", null);
        foreach (var l in available) Tab(l.Name, l.Id);
        var more = ActionButton("•••", () => EditTask(null), "CapsuleFilterButton");
        more.ToolTip = "打开待办事项编辑器";
        more.Foreground = Ink(InkTertiary);
        more.Margin = new Thickness(0, 0, 0, 4);
        tabs.Children.Add(more);
        Body.Children.Add(tabs);
        if (tag is Guid selected) rows = rows.Where(t => t.Tags.Contains(selected)).ToArray();
        Subtitle.Text = $"{Today:M月d日 dddd}    ·    {rows.Length} 项待办事项";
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
                    1 => new EllipseGeometry(new Point(12, 12), 8, 8),
                    _ => Geometry.Parse(FormattableString.Invariant(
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
            var now = Local(DateTime.UtcNow);
            var overdue = rows.Where(t => t.IsOverdue(now)).OrderBy(t => t.DueDate).ThenBy(t => t.DueTime).ToArray();
            if (overdue.Length > 0) Group($"已逾期（{overdue.Length}）", overdue);
            var upcomingDue = rows.Where(t => !t.IsOverdue(now)).OrderBy(t => t.DueDate).ThenBy(t => t.DueTime ?? TimeOnly.MaxValue).ToArray();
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
                Group(index.Projects.FirstOrDefault(p => p.Id == g.Key)?.Title ?? "个人待办事项", g);
        }
        if (rows.Length == 0)
        {
            Section("待办事项");
            var emptyText = Text(page == "搜索" ? "没有匹配的待办事项" : "这里还没有待办事项", InkTertiary);
            emptyText.Margin = new Thickness(0, 0, 12, 0);
            Line(emptyText, ActionButton("＋ 新建待办事项", () => EditTask(null), "SecondaryButton"));
        }
    }

    private void TaskLine(TaskRow item, TagRow[] labels, Appointment? appointment = null, Category? category = null)
    {
        var row = new DockPanel();
        var toggle = new CheckBox
        {
            IsChecked = item.CompletedAt != null,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 6, 0),
            ToolTip = item.CompletedAt == null ? "完成待办事项" : "撤销完成"
        };
        toggle.Click += async (_, _) =>
        {
            toggle.IsChecked = item.CompletedAt != null;
            await Run(async () =>
            {
                await api.Send<object>(HttpMethod.Put, $"tasks/{item.Id}/completion", new { completed = item.CompletedAt == null });
                await Render();
            });
        };
        if (appointment != null)
        {
            var reminder = ActionButton("提醒", () => ManageReminders(appointment), "SmallGhostButton");
            DockPanel.SetDock(reminder, Dock.Right);
            row.Children.Add(reminder);
        }
        UIElement? checklistSection = null;
        if (project != null && appointment == null)
        {
            var suite = ProjectTaskControls.CreateActionSuite(
                api,
                item,
                labels,
                editable: true,
                onChanged: () => Run(Render),
                onError: msg => Message.Text = msg);
            DockPanel.SetDock(suite.AddCheckButton, Dock.Right);
            row.Children.Add(suite.AddCheckButton);
            DockPanel.SetDock(suite.TagButton, Dock.Right);
            row.Children.Add(suite.TagButton);
            checklistSection = suite.ChecklistSection;
        }
        row.Children.Add(toggle);
        var content = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        if (category != null) content.Children.Add(Pill(category.Name, category.Color, SurfaceSidebar, new Thickness(0, 0, 8, 0)));
        if (item.When.Length > 0)
        {
            var late = item.IsOverdue(Local(DateTime.UtcNow));
            content.Children.Add(Pill(
                item.When,
                late ? AccentRed : InkSecondary,
                late ? AccentRedSoft : SurfaceSecondary,
                new Thickness(0, 0, 8, 0)));
        }
        var title = Text(item.Title, InkPrimary, 14);
        if (item.CompletedAt != null)
        {
            title.TextDecorations = TextDecorations.Strikethrough;
            title.Foreground = Ink(InkTertiary);
        }
        content.Children.Add(title);
        if (item.HasRecurrence) content.Children.Add(Text("  ↻", AccentBlue, 13));
        if (!string.IsNullOrWhiteSpace(item.Note)) content.Children.Add(Text("  ▤", InkTertiary, 12.5));
        if (item.Checklist.Length > 0)
            content.Children.Add(Text($"  {item.Checklist.Count(c => c.IsChecked)}/{item.Checklist.Length}", InkTertiary, 12));
        foreach (var label in labels.Where(l => item.Tags.Contains(l.Id)))
            content.Children.Add(Pill(label.Name, InkSecondary, SurfaceSidebar, new Thickness(8, 0, 0, 0)));
        var open = ActionButton(content, () => EditTask(item));
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        open.Padding = new Thickness(8, 6, 8, 6);
        open.Foreground = Ink(InkPrimary);
        open.ToolTip = item.Note;
        row.Children.Add(open);
        if (checklistSection != null)
        {
            var block = new StackPanel();
            block.Children.Add(row);
            block.Children.Add(checklistSection);
            Body.Children.Add(CardRow(block, hoverable: true));
        }
        else
        {
            Body.Children.Add(CardRow(row, hoverable: true));
        }
    }

    private static string HitLabel(string type) => type switch
    {
        "task" => "待办事项", "project" => "项目", "heading" => "分组", "tag" => "标签", _ => type
    };

    /// <summary>UC27：搜索页接入本机 GET /api/v1/search（快捷词路由 + 本人资源命中）。</summary>
    private async Task SearchPageView()
    {
        Symbol.Text = "\uE721";
        Symbol.Foreground = Ink(AccentBlue);
        Caption.Text = "搜索待办事项";
        var field = new TextBox
        {
            Text = query,
            MinWidth = 320,
            Margin = new Thickness(0, 0, 8, 0),
            Style = StyleOf("AppleFilledTextBoxStyle"),
            ToolTip = "搜索标题、备注、项目与标签；支持「明天」「截止日期」「重复」"
        };
        async Task Search() { query = field.Text.Trim(); tag = null; await Render(); }
        field.KeyDown += async (_, args) => { if (args.Key == Key.Enter) await Run(Search); };
        Line(field, ActionButton("搜索", Search, "PrimaryButton"));
        field.Focus();
        field.CaretIndex = query.Length;
        if (query.Length == 0)
        {
            var hint = Text("输入关键词搜索本人待办事项、项目、分组与标签；「明天」「截止日期」「重复」可直达对应视图。", InkTertiary, 13);
            hint.Margin = new Thickness(2, 6, 0, 0);
            Line(hint);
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
                Subtitle.Text = $"重复待办事项    ·    {rows.Length} 项";
                Section("重复待办事项");
                if (rows.Length == 0) Line(Text("没有启用中的重复待办事项", InkTertiary));
                foreach (var item in rows) TaskLine(item, labels);
                return;
            }
        }

        var items = result.Items ?? [];
        Subtitle.Text = $"搜索结果    ·    {items.Length} 项";
        Section("搜索结果");
        if (items.Length == 0) Line(Text("没有匹配的结果", InkTertiary));
        foreach (var hit in items)
        {
            if (hit.Type == "task" && tasks.FirstOrDefault(t => t.Id == hit.Id) is { } row)
                TaskLine(row, labels);
            else if (hit.Type == "project")
                Line(ActionButton($"{hit.Title}（个人项目）", () => Navigate("项目", hit.Id)));
            else
                Line(Pill(HitLabel(hit.Type), InkSecondary, SurfaceSecondary, new Thickness(0, 0, 8, 0)), Text(hit.Title, InkPrimary));
        }
    }

    private async Task EditTask(TaskRow? item)
    {
        var workspace = new TaskWorkspace();
        await workspace.OpenAsync(http, item?.ProjectId ?? project, item?.Id,
            page == "日历" ? day : page == "今天" ? Today : page == "即将到来" ? Today.AddDays(1) : null, page == "待定");
        if (!IsVisible) return;
        var sheet = new Window
        {
            Owner = this,
            Title = item == null ? "新建待办事项" : "待办事项详情",
            Content = workspace,
            Width = 600,
            Height = 700,
            MinWidth = 500,
            MinHeight = 560,
            Background = Ink(SurfaceCanvas),
            FontFamily = FontFamily,
            UseLayoutRounding = true,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        TextOptions.SetTextFormattingMode(sheet, TextFormattingMode.Ideal);
        sheet.ShowDialog();
        await Render();
    }
}
