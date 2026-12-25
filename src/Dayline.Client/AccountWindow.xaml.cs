using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Dayline.Client;

public partial class AccountWindow : Window
{
    private readonly DaylineApiClient _api;
    private LoginSession? _session;
    private bool _register;
    private MainWindow? workspace;
    private SessionStore? store;
    private Uri server = null!;

    private readonly Dayline.Notifications.IReminderNotificationPresenter? presenter;
    internal event Action<MainWindow>? WorkspaceCreated;
    public AccountWindow() : this(null, null) { }

    internal AccountWindow(Uri? localDemo, Dayline.Notifications.IReminderNotificationPresenter? demoPresenter)
    {
        presenter = demoPresenter;
        InitializeComponent();
        var url = localDemo?.AbsoluteUri ?? Environment.GetEnvironmentVariable("DAYLINE_API_URL") ?? "https://42.192.204.142";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttps &&
             !(localDemo != null && address.IsLoopback && address.Scheme == Uri.UriSchemeHttp)))
        {
            Forms.IsEnabled = false;
            Notice.Text = "请将 DAYLINE_API_URL 设置为有效的 HTTPS 地址。";
            _api = null!;
            return;
        }
        server = address;
        store = new SessionStore(server);
        var http = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(20) };
        Closed += (_, _) => http.Dispose();
        _api = new DaylineApiClient(http);
        Zone.ItemsSource = TimeZoneInfo.GetSystemTimeZones()
            .Select(z => TimeZoneInfo.TryConvertWindowsIdToIanaId(z.Id, out var id) ? id : z.Id)
            .Distinct().Order().ToArray();
        if (store.Read() is LoginSession saved)
        {
            Remember.IsChecked = true;
            Loaded += Restore;
            async void Restore(object sender, RoutedEventArgs args)
            {
                Loaded -= Restore;
                await RunAsync(async () =>
                {
                    _session = saved;
                    var user = await _api.GetProfileAsync(saved.SessionToken);
                    Enter(saved with { User = user });
                });
            }
        }
        Closing += (_, args) =>
        {
            if (workspace == null) return;
            args.Cancel = true;
            ReturnToWorkspace();
        };
    }

    private void ToggleMode(object sender, RoutedEventArgs e) => ShowLogin(!_register);

    private void ShowLogin(bool register)
    {
        var previous = workspace;
        workspace = null;
        Show();
        previous?.Close();
        store?.Write(null);
        if (previous != null) Remember.IsChecked = false;
        _session = null;
        _register = register;
        Secret.Clear();
        Identity.Text = Nickname.Text = Zone.Text = Notice.Text = "";
        Devices.ItemsSource = null;
        Credentials.Visibility = Visibility.Visible;
        Details.Visibility = Visibility.Collapsed;
        Heading.Text = register ? "创建账户" : "登录账户";
        Submit.Content = register ? "注册并登录" : "登录";
        Switch.Content = register ? "已有账户？登录" : "还没有账户？注册";
        Hint.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Display(Profile profile)
    {
        _session = _session! with { User = profile };
        Credentials.Visibility = Visibility.Collapsed;
        Details.Visibility = Visibility.Visible;
        Identity.Text = profile.LoginName + (profile.Email == null ? "" : $" · {profile.Email}");
        Nickname.Text = profile.DisplayName;
        Zone.Text = profile.TimeZone;
    }

    private async Task RunAsync(Func<Task> action)
    {
        Forms.IsEnabled = false;
        Notice.Text = "";
        try { await action(); }
        catch (HttpRequestException ex)
        {
            if (ex.StatusCode == HttpStatusCode.Unauthorized && _session != null) ShowLogin(false);
            Notice.Text = ex.StatusCode == null ? "连接失败，请检查服务地址和网络。" : ex.Message;
        }
        catch (TaskCanceledException) { Notice.Text = "请求超时，请重试。"; }
        catch (JsonException) { Notice.Text = "无法读取服务器响应。"; }
        finally { Forms.IsEnabled = true; }
    }

    private async void Authenticate(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        var request = _api.AuthenticateAsync(_register, Username.Text, Secret.Password);
        Secret.Clear();
        _session = await request;
        Enter(_session);
    });

    private void Enter(LoginSession session)
    {
        _session = session;
        Display(session.User);
        var client = new HttpClient(new SessionHandler(() => Dispatcher.InvokeAsync(() =>
        {
            if (_session?.SessionToken != session.SessionToken) return;
            ShowLogin(false);
            Notice.Text = "登录已过期，请重新登录。";
        }))) { BaseAddress = server, Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", session.SessionToken);
        var shell = new MainWindow(client, session.User, presenter);
        WorkspaceCreated?.Invoke(shell);
        workspace = shell;
        shell.AccountRequested += async () =>
        {
            shell.IsEnabled = false;
            Show();
            Activate();
            await RunAsync(async () => Devices.ItemsSource = await _api.GetDevicesAsync(session.SessionToken));
        };
        shell.Closed += (_, _) =>
        {
            if (workspace != shell) return;
            workspace = null;
            Close();
        };
        if (store?.Write(Remember.IsChecked == true ? session : null) == false)
            MessageBox.Show("无法写入本地会话文件，请检查用户目录权限。", "Dayline");
        shell.Show();
        Hide();
    }

    private void Back(object sender, RoutedEventArgs e) => ReturnToWorkspace();

    private void ReturnToWorkspace()
    {
        if (workspace == null) return;
        Hide();
        workspace.IsEnabled = true;
        workspace.Activate();
        workspace.ChangeZone(_session!.User.TimeZone);
    }

    private async void Save(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        Display(await _api.UpdateProfileAsync(_session!.SessionToken, Nickname.Text, Zone.Text, _session.User.Version));
        Notice.Text = "个人信息已保存。";
    });

    private async void Reload(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        Display(await _api.GetProfileAsync(_session!.SessionToken));
        Devices.ItemsSource = await _api.GetDevicesAsync(_session.SessionToken);
    });

    private async void Revoke(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        var device = (Device)((Button)sender).DataContext;
        await _api.LogoutAsync(_session!.SessionToken, device.Id);
        Devices.ItemsSource = await _api.GetDevicesAsync(_session.SessionToken);
        Notice.Text = "已撤销该设备的登录。";
    });

    private async void Logout(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        await _api.LogoutAsync(_session!.SessionToken);
        ShowLogin(false);
    });
}
