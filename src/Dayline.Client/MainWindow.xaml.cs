using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dayline.Notifications;

namespace Dayline.Client;

public partial class MainWindow : Window
{
    private readonly bool offline;
    private readonly HttpClient http;
    private readonly TaskApi api;
    private readonly ReminderCenterControl reminders = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly Guid user;
    private TimeZoneInfo zone;
    private string page = "今天";
    private Guid? project;
    private Guid? team;
    private DateTime day;
    private string query = "";
    private bool busy;
    private ProjectIndex index = new([], []);
    private TaskRow[] tasks = [];
    internal event Action? AccountRequested;
    internal bool IsWorking => busy;
    internal Task Ready { get; private set; } = Task.CompletedTask;

    public MainWindow(HttpClient client, Profile profile, IReminderNotificationPresenter? presenter = null, bool offline = false)
    {
        InitializeComponent();
        this.offline = offline;
        if (offline)
        {
            Title = "Dayline · 本机模式 · " + profile.DisplayName;
            SettingsButton.ToolTip = "返回登录，使用共享项目";
        }
        http = client;
        api = new(client);
        user = profile.Id;
        zone = TimeZoneInfo.TryFindSystemTimeZoneById(profile.TimeZone, out var found) ? found : TimeZoneInfo.Local;
        day = Today;
        reminders.UseZone(zone);
        Loaded += (_, _) => Ready = Run(async () =>
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Dayline", user.ToString("N"), "notifications.json");
            await reminders.ConnectAsync(http, presenter, presenter == null
                ? new FileReminderNotificationStore(file) : new InMemoryReminderNotificationStore());
            reminders.OpenScheduleRequested += (_, id) => Dispatcher.InvokeAsync(() =>
            {
                if (!IsVisible) return;
                Activate();
                new ScheduleDetailWindow(id, http, zone) { Owner = this }.Show();
            });
            if (reminders.ToastDispatcher is { } dispatcher)
                _ = new ReminderPollingService(dispatcher).RunAsync(lifetime.Token);
            await Render();
        });
        Closed += (_, _) =>
        {
            lifetime.Cancel();
            reminders.Disconnect();
            lifetime.Dispose();
            http.Dispose();
        };
    }

    internal void ChangeZone(string name)
    {
        zone = TimeZoneInfo.TryFindSystemTimeZoneById(name, out var found) ? found : TimeZoneInfo.Local;
        day = Today;
        reminders.UseZone(zone);
        _ = Run(Render);
    }

    private DateTime Today => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date;
    private DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
    private static SolidColorBrush Ink(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static TextBlock Text(string value, string color = "#292E35", double size = 14) =>
        new() { Text = value, Foreground = Ink(color), FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap };
    private static TextBlock NavIcon(string value, string color) => new()
    {
        Text = value, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15,
        Foreground = Ink(color), VerticalAlignment = VerticalAlignment.Center, Width = 25
    };
    private async Task Run(Func<Task> work)
    {
        if (busy || lifetime.IsCancellationRequested) return;
        busy = true;
        Message.Text = "";
        try { await work(); }
        catch (Exception ex)
        {
            Message.Text = ex is TaskCanceledException ? "连接超时，请重试。" : ex.Message;
            if (Body.Children.Count == 0)
                Body.Children.Add(Text(Message.Text, "#AB3640"));
        }
        finally { busy = false; }
    }

    private Button ActionButton(object caption, Func<Task> action)
    {
        var button = new Button { Content = caption };
        button.Click += async (_, _) => await Run(action);
        return button;
    }
    private void Section(string name)
    {
        var label = Text(name, "#096FF0", 15);
        label.FontWeight = FontWeights.SemiBold;
        Body.Children.Add(new Border { Child = label, Margin = new Thickness(0,28,0,6),
            Padding = new Thickness(0,0,0,6), BorderBrush = Ink("#E6E9ED"), BorderThickness = new Thickness(0,0,0,1) });
    }
    private void Line(params UIElement[] elements)
    {
        var row = new WrapPanel { Margin = new Thickness(0,3,0,3) };
        foreach (var el in elements) row.Children.Add(el);
        Body.Children.Add(row);
    }

    private void Nav(string name, string glyph, string color, int? count = null, Guid? id = null)
    {
        var selected = id != null ? project == id : page == name && project == null;
        var row = new DockPanel();
        row.Children.Add(NavIcon(glyph, color));
        if (name == "今天" && id == null)
        {
            var overdue = viewSnapshots.TryGetValue("今天", out var snap) ? snap.OverdueCount : 0;
            if (overdue > 0)
            {
                var badge = new Border { Background = Ink("#FF4770"), CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6,0,6,0), Margin = new Thickness(0,0,6,0),
                    VerticalAlignment = VerticalAlignment.Center, Child = Text(overdue.ToString(), "#FFFFFF", 12),
                    ToolTip = "逾期任务" };
                DockPanel.SetDock(badge, Dock.Right);
                row.Children.Add(badge);
            }
        }
        if (count > 0)
        {
            var number = Text(count.ToString()!, "#848A93", 12);
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
        }
        var label = Text(name);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(label);
        var button = ActionButton(row, () => Navigate(id == null ? name : "项目", id));
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Padding = new Thickness(9,5,9,5);
        button.ToolTip = name;
        if (selected) button.Background = Ink("#DFE3E8");
        Side.Children.Add(button);
        if (selected) { Caption.Text = name; Symbol.Text = glyph; Symbol.Foreground = Ink(id == null ? color : "#1476EF"); }
    }

    internal async Task Navigate(string name, Guid? id = null)
    {
        page = name;
        project = id;
        tag = null;
        query = "";
        Scroller.ScrollToTop();
        await Render();
    }

    private async Task Render()
    {
        var fetched = api.Read<TaskPage<TaskRow>>("tasks");
        var projects = api.Read<ProjectIndex>("projects");
        await Task.WhenAll(fetched, projects);
        index = await projects;
        tasks = (await fetched).Items;
        viewSnapshots = await LoadSmartViews();
        if (project != null && !index.Projects.Any(p => p.Id == project && p.Status == "ACTIVE"))
        { project = null; page = "今天"; }
        Side.Children.Clear();
        Body.Children.Clear();
        Subtitle.Text = "";
        Symbol.Visibility = Visibility.Visible;
        ProgressRing.Visibility = Visibility.Collapsed;
        foreach (var (name, glyph, color) in new[] {
            ("收件箱","\uE8B7","#419EFF"),("今天","\uE735","#FFBB00"),("即将到来","\uE787","#FC5278"),
            ("截止","\uE8A5","#D05A6E"),
            ("随时","\uE81E","#20AB99"),("某天","\uE7B8","#9EB962"),("日志簿","\uE73E","#3DB477") })
            Nav(name, glyph, color, viewSnapshots.TryGetValue(name, out var snap) ? snap.TaskIds.Length : Filter(name).Count());
        Side.Children.Add(new Border { Height = 18 });
        Nav("日历","\uE787","#FB5672");
        if (!offline) Nav("共享项目","\uE716","#687DE3");
        Nav("提醒中心","\uEA8F","#F09837");
        foreach (var area in index.Areas.Cast<AreaRow?>().Append(null))
        {
            var group = index.Projects.Where(p => p.Status == "ACTIVE" && p.AreaId == area?.Id).ToArray();
            if (group.Length == 0) continue;
            var title = Text(area?.Name ?? "个人项目", "#656D77", 13);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(10,23,0,6);
            Side.Children.Add(title);
            foreach (var p in group) Nav(p.Title,"\uEA3A","#939BA5",id:p.Id);
        }
        switch (page)
        {
            case "日历": await CalendarPage(); break;
            case "共享项目": await TeamPage(); break;
            case "提醒中心": Body.Children.Add(reminders); break;
            default: await TaskPageView(); break;
        }
    }

    private void Settings(object sender, RoutedEventArgs e) => AccountRequested?.Invoke();
    private async void Projects(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var window = new ProjectWindow(api) { Owner = this };
        window.ShowDialog();
        if (window.OpenProject is Guid id) await Navigate("项目", id);
        else await Render();
    });
    private async void RefreshClick(object sender, RoutedEventArgs e) => await Run(Render);
    private async void NewClick(object sender, RoutedEventArgs e) => await Run(() => EditTask(null));
    private async void CalendarClick(object sender, RoutedEventArgs e) => await Run(() => Navigate("日历"));
    private async void SearchClick(object sender, RoutedEventArgs e) => await Run(() => Navigate("搜索"));
}
