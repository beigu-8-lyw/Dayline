using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dayline.Client;

public partial class ProjectWindow : Window
{
    private readonly TaskApi api;
    private static readonly AreaRow All = new(null, "全部领域", 0, 0);
    private static readonly AreaRow None = new(null, "无分区", 0, 0);
    private ProjectIndex index = new([], []);
    private ProjectDetail? detail;
    private bool busy;
    private AreaRow Filter => Areas.SelectedItem as AreaRow ?? All;
    public Guid? OpenProject { get; private set; }

    public ProjectWindow(TaskApi api)
    {
        this.api = api;
        InitializeComponent();
    }

    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        IsEnabled = false;
        Error.Text = "";
        try { await action(); }
        catch (Exception ex) { Error.Text = ex.Message; }
        finally { busy = false; IsEnabled = true; }
    }

    private async void LoadWindow(object sender, RoutedEventArgs e) => await Run(() => Refresh(All));
    private async void FilterChanged(object sender, RoutedEventArgs e) => await Run(() => ListProjects(null));
    private async void Selected(object sender, SelectionChangedEventArgs e) => await Run(ShowProject);
    private async void Clicked(object sender, RoutedEventArgs e) => await Run(() => Act((string)((Button)sender).Tag));

    private async Task Refresh(AreaRow area, Guid? focus = null)
    {
        index = await api.Read<ProjectIndex>("projects");
        Areas.ItemsSource = index.Areas.Prepend(None).Prepend(All);
        Areas.SelectedItem = index.Areas.FirstOrDefault(x => x.Id == area.Id) ?? (area == None ? None : All);
        Destination.ItemsSource = index.Areas.Prepend(None);
        await ListProjects(focus);
    }

    private async Task ListProjects(Guid? focus)
    {
        var editingArea = Filter.Id != null;
        EditArea.IsEnabled = RemoveArea.IsEnabled = editingArea;
        var history = History.IsChecked == true;
        var rows = index.Projects.Where(x => (x.Status != "ACTIVE") == history &&
            (Filter == All || x.AreaId == Filter.Id)).ToArray();
        ListLabel.Text = $"{(history ? "日志簿" : "进行中")} · {rows.Length}";
        Projects.ItemsSource = rows;
        Projects.SelectedItem = rows.FirstOrDefault(x => x.Id == focus) ?? rows.FirstOrDefault();
        await ShowProject();
    }

    private async Task ShowProject()
    {
        detail = null;
        Editor.Visibility = Details.Visibility = Visibility.Collapsed;
        Caption.Text = Filter == All ? "暂无项目" : $"「{Filter.Name}」暂无项目";
        if (Projects.SelectedItem is not ProjectSummary row) return;
        var detailTask = api.Read<ProjectDetail>($"projects/{row.Id}");
        var tasksTask = api.Read<TaskPage<TaskRow>>($"tasks?projectId={row.Id}");
        var labelsTask = api.Read<TaskPage<TagRow>>("tags");
        await Task.WhenAll(detailTask, tasksTask, labelsTask);
        detail = await detailTask;
        var fullTasks = (await tasksTask).Items.ToDictionary(t => t.Id);
        var labels = (await labelsTask).Items;
        var orderedTasks = detail.Tasks
            .Select(t => fullTasks.TryGetValue(t.Id, out var full)
                ? full
                : new TaskRow(t.Id, t.Title, null, null, null, false, t.CompletedAt, row.Id, t.HeadingId, [], [], false, 1))
            .ToArray();
        var p = detail.Project;
        var active = p.Status == "ACTIVE";
        Caption.Text = active ? "项目详情" : "日志簿 · 只读";
        Editor.Visibility = Details.Visibility = Visibility.Visible;
        Editor.IsEnabled = active;
        ProjectName.Text = p.Title;
        Goal.Text = p.Goal;
        Destination.SelectedItem = index.Areas.FirstOrDefault(x => x.Id == p.AreaId) ?? None;
        Complete.Visibility = Archive.Visibility = OpenTasks.Visibility = HeadingEditor.Visibility =
            active ? Visibility.Visible : Visibility.Collapsed;
        Save.Content = "保存项目";
        ProgressText.Text = detail.Progress == null ? "暂无待办事项" :
            $"已完成 {detail.Completed} / {detail.Total}    {detail.Progress:P0}";
        Progress.Value = detail.Progress ?? 0;
        Progress.Visibility = detail.Progress == null ? Visibility.Collapsed : Visibility.Visible;
        Headings.ItemsSource = detail.Headings;
        Headings.SelectedIndex = detail.Headings.Length > 0 ? 0 : -1;
        FillHeading();
        TaskGroups.Children.Clear();
        var groups = orderedTasks.ToLookup(t => t.HeadingId);
        foreach (var h in detail.Headings) AddGroup(h.Label, groups[h.Id], labels, active);
        AddGroup("未分组", groups[null], labels, active);
    }

    private void AddGroup(string label, IEnumerable<TaskRow> tasks, TagRow[] labels, bool active)
    {
        TaskGroups.Children.Add(new TextBlock
        {
            Text = label,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13.5,
            Foreground = (Brush)FindResource("AppleTextSecondaryBrush"),
            Margin = new Thickness(2, 10, 2, 4),
            TextWrapping = TextWrapping.Wrap
        });
        foreach (var task in tasks)
        {
            var done = task.CompletedAt != null;
            var topRow = new DockPanel();

            var suite = ProjectTaskControls.CreateActionSuite(
                api,
                task,
                labels,
                editable: active,
                onChanged: () => Run(ShowProject),
                onError: msg => Error.Text = msg);
            DockPanel.SetDock(suite.AddCheckButton, Dock.Right);
            topRow.Children.Add(suite.AddCheckButton);
            DockPanel.SetDock(suite.TagButton, Dock.Right);
            topRow.Children.Add(suite.TagButton);

            var toggle = new CheckBox
            {
                IsChecked = done,
                IsEnabled = active,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 8, 0),
                ToolTip = done ? "撤销完成" : "完成待办事项"
            };
            toggle.Click += async (_, _) =>
            {
                toggle.IsChecked = done;
                await Run(async () =>
                {
                    await api.Send<object>(HttpMethod.Put, $"tasks/{task.Id}/completion", new { completed = !done });
                    await ShowProject();
                });
            };
            DockPanel.SetDock(toggle, Dock.Left);
            topRow.Children.Add(toggle);

            var summary = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            if (task.When.Length > 0)
            {
                summary.Children.Add(BuildMiniPill(task.When, "#6E6E73", "#F2F2F7", new Thickness(0, 0, 6, 0)));
            }
            var title = new TextBlock
            {
                Text = task.Title,
                Foreground = (Brush)FindResource(done ? "AppleTextTertiaryBrush" : "AppleTextPrimaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            if (done) title.TextDecorations = TextDecorations.Strikethrough;
            summary.Children.Add(title);

            if (task.HasRecurrence)
            {
                summary.Children.Add(new TextBlock
                {
                    Text = "  ↻",
                    FontSize = 13,
                    Foreground = (Brush)FindResource("AppleBlueBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            if (task.Checklist.Length > 0)
            {
                summary.Children.Add(new TextBlock
                {
                    Text = $"  {task.Checklist.Count(c => c.IsChecked)}/{task.Checklist.Length}",
                    FontSize = 12,
                    Foreground = (Brush)FindResource("AppleTextTertiaryBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            foreach (var tag in labels.Where(l => task.Tags.Contains(l.Id)))
            {
                summary.Children.Add(BuildMiniPill(tag.Name, "#6E6E73", "#EFEFF4", new Thickness(6, 0, 0, 0)));
            }
            topRow.Children.Add(summary);

            var cardContent = new StackPanel();
            cardContent.Children.Add(topRow);
            cardContent.Children.Add(suite.ChecklistSection);

            var normalBg = (Brush)FindResource("AppleSubtleSurfaceBrush");
            var hoverBg = (Brush)FindResource("AppleSidebarBrush");
            var card = new Border
            {
                Background = normalBg,
                BorderBrush = (Brush)FindResource("AppleCardBorderBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(2, 2, 2, 2),
                Child = cardContent
            };
            card.MouseEnter += (_, _) => card.Background = hoverBg;
            card.MouseLeave += (_, _) => card.Background = normalBg;
            TaskGroups.Children.Add(card);
        }
    }

    private static Border BuildMiniPill(string text, string fgHex, string bgHex, Thickness margin) =>
        new()
        {
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgHex)),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(7, 1.5, 7, 1.5),
            Margin = margin,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fgHex))
            }
        };

    private void HeadingChanged(object sender, SelectionChangedEventArgs e) => FillHeading();

    private void FillHeading()
    {
        var h = Headings.SelectedItem as HeadingRow;
        HeadingName.Text = h?.Title ?? "";
        HeadingOrder.Text = (h?.SortOrder ?? 0).ToString();
        Archived.IsChecked = h?.Archived == true;
        EditHeading.IsEnabled = DeleteHeading.IsEnabled = DeleteWithTasks.IsEnabled = h != null;
    }

    private static int Order(TextBox box) => int.TryParse(box.Text, out int n) && n >= 0
        ? n : throw new ArgumentException("排序序号须为非负整数");

    private MessageBoxResult Ask(string message) => MessageBox.Show(this, message,
        "确认操作", MessageBoxButton.YesNo,
        MessageBoxImage.Warning, MessageBoxResult.No);

    private async Task Act(string key)
    {
        var p = detail?.Project;
        var h = Headings.SelectedItem as HeadingRow;
        var path = $"projects/{p?.Id}";
        switch (key)
        {
            case "new":
                detail = null;
                Projects.SelectedIndex = -1;
                Caption.Text = "新建项目";
                ProjectName.Clear();
                Goal.Clear();
                Editor.IsEnabled = true;
                Editor.Visibility = Visibility.Visible;
                Complete.Visibility = Archive.Visibility = Details.Visibility = Visibility.Collapsed;
                Save.Content = "创建项目";
                Destination.SelectedItem = Filter == All ? None : Filter;
                return;
            case "tasks":
                OpenProject = p!.Id;
                Close();
                return;
            case "addArea":
            case "editArea":
                IsEnabled = true;
                var savedArea = PromptAreaDialog(key == "addArea");
                IsEnabled = false;
                if (savedArea != null) await Refresh(savedArea, p?.Id);
                return;
            case "deleteArea":
                var ids = index.Projects.Where(x => x.AreaId == Filter.Id).Select(x => x.Id).ToArray();
                if (Ask($"删除领域“{Filter.Name}”？共 {ids.Length} 个项目（含日志簿）将移至无分区，待办事项全部保留。") != MessageBoxResult.Yes) return;
                await api.Send<object>(HttpMethod.Post, $"areas/{Filter.Id}/delete",
                    new { action = "keep", affectedIds = ids }, Filter.Version);
                await Refresh(None, p?.Id);
                return;
            case "save":
                var dest = (AreaRow)Destination.SelectedItem;
                var saved = await api.Send<ProjectRow>(p == null ? HttpMethod.Post : HttpMethod.Put,
                    p == null ? "projects" : path, new { title = ProjectName.Text, goal = Goal.Text, areaId = dest.Id }, p?.Version);
                History.IsChecked = false;
                await Refresh(dest, saved.Id);
                return;
            case "complete":
            case "archive":
                if (Ask($"确认{(key == "complete" ? "完成" : "归档")}“{p!.Title}”？项目和待办事项将移至只读日志簿，项目内源待办事项将停止重复。") != MessageBoxResult.Yes) return;
                await api.Send<object>(HttpMethod.Post, $"{path}/{key}", version: p.Version);
                break;
            case "addHeading":
            case "editHeading":
                var add = key == "addHeading";
                var heading = await api.Send<HeadingRow>(add ? HttpMethod.Post : HttpMethod.Put,
                    add ? $"{path}/headings" : $"{path}/headings/{h!.Id}",
                    new { title = HeadingName.Text, sortOrder = Order(HeadingOrder), archived = Archived.IsChecked == true },
                    add ? null : h!.Version);
                await ShowProject();
                Headings.SelectedItem = detail!.Headings.FirstOrDefault(x => x.Id == heading.Id);
                return;
            case "deleteHeading":
            case "deleteWithTasks":
                var tasks = detail!.Tasks.Where(t => t.HeadingId == h!.Id).ToArray();
                var delete = key == "deleteWithTasks";
                var impact = delete ? $"将一并删除 {tasks.Length} 项待办事项并停止其重复规则" :
                    $"将保留 {tasks.Length} 项待办事项并移至原项目未分组区";
                if (Ask($"删除分组“{h!.Title}”？{impact}。") != MessageBoxResult.Yes) return;
                await api.Send<object>(HttpMethod.Post, $"{path}/headings/{h.Id}/delete",
                    new { action = delete ? "delete" : "keep",
                        affectedIds = tasks.Select(t => t.Id) }, h.Version);
                break;
        }
        await Refresh(Filter, p?.Id);
    }

    private AreaRow? PromptAreaDialog(bool adding)
    {
        if (!adding && Filter.Id == null) return null;
        var theme = new ResourceDictionary
        {
            Source = new Uri("/Dayline.Client;component/Themes/AppleTheme.xaml", UriKind.Relative)
        };
        var panel = new StackPanel { Margin = new Thickness(26, 22, 26, 22) };
        var dialog = new Window
        {
            Title = adding ? "新建领域" : "编辑领域",
            Owner = this,
            Width = 400,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = FontFamily,
            FontSize = 14,
            Background = (System.Windows.Media.Brush)theme["AppleCanvasBrush"],
            Foreground = (System.Windows.Media.Brush)theme["AppleTextPrimaryBrush"],
            UseLayoutRounding = true,
            Resources = theme,
            Content = panel
        };
        System.Windows.Media.TextOptions.SetTextFormattingMode(dialog, System.Windows.Media.TextFormattingMode.Ideal);

        panel.Children.Add(new TextBlock
        {
            Text = adding ? "新建领域" : "编辑领域",
            Style = (Style)theme["AppleDialogTitleText"],
            Margin = new Thickness(0, 0, 0, 16)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "领域名称",
            Style = (Style)theme["AppleFieldLabelText"]
        });
        var nameBox = new TextBox
        {
            Text = adding ? "" : Filter.Name,
            MaxLength = 200,
            Style = (Style)theme["AppleTextBoxStyle"]
        };
        panel.Children.Add(nameBox);

        TextBox? orderBox = null;
        if (!adding)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "排序序号（数值小的排在前面）",
                Style = (Style)theme["AppleFieldLabelText"],
                Margin = new Thickness(1, 14, 0, 5)
            });
            orderBox = new TextBox
            {
                Text = Filter.SortOrder.ToString(),
                Style = (Style)theme["AppleTextBoxStyle"]
            };
            panel.Children.Add(orderBox);
        }

        var errorText = new TextBlock
        {
            Foreground = (System.Windows.Media.Brush)theme["AppleRedBrush"],
            FontSize = 12.5,
            Margin = new Thickness(2, 10, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        panel.Children.Add(errorText);

        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        var cancelBtn = new Button
        {
            Content = "取消",
            IsCancel = true,
            Style = (Style)theme["SecondaryButton"],
            Margin = new Thickness(0, 0, 8, 0)
        };
        var submitBtn = new Button
        {
            Content = adding ? "创建" : "保存",
            IsDefault = true,
            Style = (Style)theme["PrimaryButton"]
        };
        actions.Children.Add(cancelBtn);
        actions.Children.Add(submitBtn);
        panel.Children.Add(actions);

        AreaRow? result = null;
        dialog.Closing += (_, e) => e.Cancel = !panel.IsEnabled;
        submitBtn.Click += async (_, _) =>
        {
            panel.IsEnabled = false;
            errorText.Text = "";
            try
            {
                var sortOrder = adding
                    ? (index.Areas.Length == 0 ? 0 : index.Areas.Max(x => x.SortOrder) + 1)
                    : Order(orderBox!);
                result = await api.Send<AreaRow>(
                    adding ? HttpMethod.Post : HttpMethod.Put,
                    adding ? "areas" : $"areas/{Filter.Id}",
                    new { name = nameBox.Text, sortOrder },
                    adding ? null : Filter.Version);
                panel.IsEnabled = true;
                if (dialog.IsVisible) dialog.DialogResult = true;
            }
            catch (Exception ex)
            {
                errorText.Text = ex.Message;
            }
            finally
            {
                panel.IsEnabled = true;
            }
        };
        dialog.Loaded += (_, _) =>
        {
            nameBox.Focus();
            nameBox.SelectAll();
        };
        return dialog.ShowDialog() == true ? result : null;
    }
}
