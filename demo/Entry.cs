using System.Windows;
using System.Windows.Controls;
using Dayline.Client;
using Dayline.Notifications;

namespace Dayline.Demo;

public static class Entry
{
    [STAThread]
    public static int Main(string[] args)
    {
        var smoke = args.Contains("--smoke");
        var app = new Application();
        var tasks = new TaskWorkspace();
        var editor = new SharedScheduleEditor();
        var partner = new SharedScheduleEditor();
        var reminders = new ReminderCenterControl();
        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "个人任务", Content = tasks });
        tabs.Items.Add(new TabItem { Header = "共享日程 · 参与者", Content = editor });
        tabs.Items.Add(new TabItem { Header = "共享日程 · 发布者", Content = partner });
        tabs.Items.Add(new TabItem { Header = "日程提醒", Content = reminders });
        var window = new Window { Title = "Dayline · B 模块演示（临时数据）", Content = tabs,
            Width = 1024, Height = 760, MinWidth = 800, MinHeight = 580, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        var host = new DemoHost();
        using var clients = new System.Threading.CancellationTokenSource();
        app.Startup += async (_, _) =>
        {
            try
            {
                await Task.Run(host.Start);
                var user = host.Client(host.Owner);
                var other = host.Client(host.Partner);
                clients.Token.Register(user.Dispose);
                clients.Token.Register(other.Dispose);
                await tasks.ConnectAsync(user);
                await editor.ConnectAsync(user, host.Schedule);
                await partner.ConnectAsync(other, host.Schedule);
                // UC46：smoke 用应用内降级 presenter，避免 CI 无桌面环境时弹 Toast
                await reminders.ConnectAsync(user, smoke ? new InAppOnlyPresenter() : null);
                reminders.OpenScheduleRequested += (_, sid) =>
                {
                    window.Activate();
                    new ScheduleDetailWindow(sid, user).Show();
                };
                if (!smoke && reminders.ToastDispatcher is not null)
                {
                    var polling = new ReminderPollingService(reminders.ToastDispatcher, TimeSpan.FromSeconds(30));
                    _ = polling.RunAsync(clients.Token);
                }
                if (smoke)
                {
                    if (tasks.TaskCount != 1 || editor.ScheduleTitle != "团队评审" ||
                        partner.ScheduleTitle != editor.ScheduleTitle)
                        throw new InvalidOperationException("WPF 数据加载失败");
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    await WorkspaceSmoke.Run(host);
                    app.Shutdown(0);
                }
            }
            catch (Exception ex)
            {
                if (smoke) Console.Error.WriteLine(ex);
                else MessageBox.Show(ex.Message, "启动失败");
                app.Shutdown(1);
            }
        };
        var result = smoke ? app.Run() : app.Run(window);
        clients.Cancel();
        host.DisposeAsync().AsTask().GetAwaiter().GetResult();
        return result;
    }
}


/// <summary>smoke / 无系统通知环境：直接降级为应用内提示条，不弹 Windows Toast。</summary>
internal sealed class InAppOnlyPresenter : IReminderNotificationPresenter
{
    public Task<NotificationOutcome> ShowAsync(ReminderNotification notification, CancellationToken cancellationToken = default)
        => Task.FromResult(NotificationOutcome.DegradedToInApp);
}
