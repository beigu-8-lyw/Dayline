using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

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
        AreaName.Text = Filter.Id == null ? "" : Filter.Name;
        AreaOrder.Text = Filter.SortOrder.ToString();
        EditArea.IsEnabled = RemoveArea.IsEnabled = Filter.Id != null;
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
        Caption.Text = "暂无项目";
        if (Projects.SelectedItem is not ProjectSummary row) return;
        detail = await api.Read<ProjectDetail>($"projects/{row.Id}");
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
        ProgressText.Text = detail.Progress == null ? "暂无任务" :
            $"已完成 {detail.Completed} / {detail.Total}    {detail.Progress:P0}";
        Progress.Value = detail.Progress ?? 0;
        Progress.Visibility = detail.Progress == null ? Visibility.Collapsed : Visibility.Visible;
        Headings.ItemsSource = detail.Headings;
        Headings.SelectedIndex = detail.Headings.Length > 0 ? 0 : -1;
        FillHeading();
        TaskGroups.Children.Clear();
        var groups = detail.Tasks.ToLookup(t => t.HeadingId);
        foreach (var h in detail.Headings) AddGroup(h.Label, groups[h.Id]);
        AddGroup("未分组", groups[null]);
    }

    private void AddGroup(string label, IEnumerable<ProjectTask> tasks)
    {
        TaskGroups.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(2, 8, 2, 4), TextWrapping = TextWrapping.Wrap });
        foreach (var task in tasks)
            TaskGroups.Children.Add(new TextBlock { Text = (task.CompletedAt == null ? "○  " : "✓  ") + task.Title,
                Margin = new Thickness(10, 3, 2, 3), TextWrapping = TextWrapping.Wrap });
    }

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
                var area = await api.Send<AreaRow>(key == "addArea" ? HttpMethod.Post : HttpMethod.Put,
                    key == "addArea" ? "areas" : $"areas/{Filter.Id}",
                    new { name = AreaName.Text, sortOrder = Order(AreaOrder) }, key == "addArea" ? null : Filter.Version);
                await Refresh(area, p?.Id);
                return;
            case "deleteArea":
                var ids = index.Projects.Where(x => x.AreaId == Filter.Id).Select(x => x.Id).ToArray();
                if (Ask($"删除领域“{Filter.Name}”？共 {ids.Length} 个项目（含日志簿）将移至无分区，任务全部保留。") != MessageBoxResult.Yes) return;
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
                if (Ask($"确认{(key == "complete" ? "完成" : "归档")}“{p!.Title}”？项目和任务将移至只读日志簿，项目内源任务将停止重复。") != MessageBoxResult.Yes) return;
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
                var impact = delete ? $"将一并删除 {tasks.Length} 项任务并停止其重复规则" :
                    $"将保留 {tasks.Length} 项任务并移至原项目未分组区";
                if (Ask($"删除分组“{h!.Title}”？{impact}。") != MessageBoxResult.Yes) return;
                await api.Send<object>(HttpMethod.Post, $"{path}/headings/{h.Id}/delete",
                    new { action = delete ? "delete" : "keep",
                        affectedIds = tasks.Select(t => t.Id) }, h.Version);
                break;
        }
        await Refresh(Filter, p?.Id);
    }
}
