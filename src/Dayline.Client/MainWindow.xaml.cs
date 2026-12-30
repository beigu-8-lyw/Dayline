using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dayline.Notifications;

namespace Dayline.Client;

public partial class MainWindow : Window
{
    // Apple / macOS Sonoma + Things 3 Semantic Tokens
    private const string InkPrimary = "#1D1D1F";
    private const string InkSecondary = "#6E6E73";
    private const string InkTertiary = "#86868B";
    private const string AccentBlue = "#007AFF";
    private const string AccentBlueSoft = "#EAF3FF";
    private const string AccentRed = "#FF3B30";
    private const string AccentRedSoft = "#FFF2F2";
    private const string AccentOrange = "#FF9500";
    private const string AccentOrangeSoft = "#FFF4E5";
    private const string AccentGreen = "#34C759";
    private const string AccentGreenSoft = "#EAF9EE";
    private const string AccentPurple = "#5856D6";
    private const string AccentPurpleSoft = "#EFEFFE";
    private const string SurfaceCanvas = "#FFFFFF";
    private const string SurfaceSidebar = "#F5F5F7";
    private const string SurfaceSubtle = "#FAFAFC";
    private const string SurfaceSecondary = "#F2F2F7";
    private const string SurfaceSelected = "#E5E5EA";
    private const string BorderDivider = "#E5E5EA";
    private const string BorderCard = "#E8E8ED";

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
    private Style StyleOf(string key) => (Style)FindResource(key);

    private static TextBlock Text(string value, string color = InkPrimary, double size = 14) =>
        new()
        {
            Text = value,
            Foreground = Ink(color),
            FontSize = size,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

    private TextBlock NavIcon(string value, string color) => new()
    {
        Text = value,
        FontFamily = (FontFamily)FindResource("AppleIconFontFamily"),
        FontSize = 15,
        Foreground = Ink(color),
        VerticalAlignment = VerticalAlignment.Center,
        Width = 26
    };

    private static Border Pill(string value, string foreground, string background, Thickness? margin = null)
    {
        var label = Text(value, foreground, 11.5);
        label.FontWeight = FontWeights.Medium;
        label.TextWrapping = TextWrapping.NoWrap;
        return new Border
        {
            Background = Ink(background),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = margin ?? new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = label
        };
    }

    private static Border CardRow(UIElement child, bool hoverable = false)
    {
        var card = new Border
        {
            Background = Ink(hoverable ? SurfaceCanvas : SurfaceSubtle),
            BorderBrush = Ink(hoverable ? SurfaceCanvas : BorderCard),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = hoverable ? new Thickness(8, 2, 8, 2) : new Thickness(14, 9, 14, 9),
            Margin = hoverable ? new Thickness(-8, 1, -8, 1) : new Thickness(0, 4, 0, 4),
            Child = child
        };
        if (hoverable)
        {
            card.MouseEnter += (_, _) => card.Background = Ink(SurfaceSidebar);
            card.MouseLeave += (_, _) => card.Background = Ink(SurfaceCanvas);
        }
        return card;
    }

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
                Body.Children.Add(Text(Message.Text, AccentRed));
        }
        finally { busy = false; }
    }

    private Button ActionButton(object caption, Func<Task> action, string style = "GhostButton")
    {
        var button = new Button { Content = caption, Style = StyleOf(style) };
        button.Click += async (_, _) => await Run(action);
        return button;
    }

    private void Section(string name)
    {
        var label = Text(name, InkPrimary, 15);
        label.FontWeight = FontWeights.SemiBold;
        Body.Children.Add(new Border
        {
            Child = label,
            Margin = new Thickness(0, 26, 0, 8),
            Padding = new Thickness(0, 0, 0, 7),
            BorderBrush = Ink(BorderDivider),
            BorderThickness = new Thickness(0, 0, 0, 1)
        });
    }

    private void Line(params UIElement[] elements)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var el in elements) row.Children.Add(el);
        Body.Children.Add(row);
    }

    private void Nav(string name, string glyph, string color, int? count = null, Guid? id = null)
    {
        var selected = id != null ? project == id : page == name && project == null;
        var row = new DockPanel();
        row.Children.Add(NavIcon(glyph, selected && id != null ? AccentBlue : color));
        if (name == "今天" && id == null)
        {
            var overdue = viewSnapshots.TryGetValue("今天", out var snap) ? snap.OverdueCount : 0;
            if (overdue > 0)
            {
                var badgeText = Text(overdue.ToString(), "#FFFFFF", 11.5);
                badgeText.FontWeight = FontWeights.SemiBold;
                var badge = new Border
                {
                    Background = Ink(AccentRed),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(6.5, 0.5, 6.5, 0.5),
                    Margin = new Thickness(4, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = badgeText,
                    ToolTip = "逾期待办事项"
                };
                DockPanel.SetDock(badge, Dock.Right);
                row.Children.Add(badge);
            }
        }
        if (count > 0)
        {
            var number = Text(count.ToString()!, selected ? InkSecondary : InkTertiary, 12);
            if (selected) number.FontWeight = FontWeights.Medium;
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
        }
        var label = Text(name, InkPrimary, 13.5);
        if (selected) label.FontWeight = FontWeights.SemiBold;
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(label);
        var button = ActionButton(row, () => Navigate(id == null ? name : "项目", id));
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.Padding = new Thickness(10, 6, 10, 6);
        button.Margin = new Thickness(0, 1, 0, 1);
        button.ToolTip = name;
        if (selected) button.Background = Ink(SurfaceSelected);
        Side.Children.Add(button);
        if (selected)
        {
            Caption.Text = name;
            Symbol.Text = glyph;
            Symbol.Foreground = Ink(id == null ? color : AccentBlue);
        }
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
            ("待办事项", "\uE73A", AccentBlue),
            ("收件箱", "\uE8B7", AccentBlue),
            ("今天", "\uE735", AccentOrange),
            ("即将到来", "\uE787", AccentRed),
            ("截止", "\uE8A5", "#E0352B"),
            ("随时", "\uE81E", "#30B0C7"),
            ("待定", "\uE7B8", "#B59469"),
            ("日志簿", "\uE73E", AccentGreen) })
            Nav(name, glyph, color, viewSnapshots.TryGetValue(name, out var snap) ? snap.TaskIds.Length : Filter(name).Count());
        Side.Children.Add(new Border { Height = 16 });
        Nav("日历", "\uE787", AccentRed);
        if (!offline) Nav("共享项目", "\uE716", AccentPurple);
        Nav("提醒中心", "\uEA8F", AccentOrange);
        foreach (var area in index.Areas.Cast<AreaRow?>().Append(null))
        {
            var group = index.Projects.Where(p => p.Status == "ACTIVE" && p.AreaId == area?.Id).ToArray();
            if (group.Length == 0) continue;
            var title = Text(area?.Name ?? "个人项目", InkTertiary, 11.5);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(10, 20, 0, 5);
            Side.Children.Add(title);
            foreach (var p in group) Nav(p.Title, "\uEA3A", InkTertiary, id: p.Id);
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
