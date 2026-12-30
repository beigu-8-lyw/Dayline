using System.IO;
using Dayline.Local;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dayline.Client;

namespace Dayline.Demo;

internal static class WorkspaceSmoke
{
    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T item) yield return item;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var match in Find<T>(child)) yield return match;
    }

    public static async Task Run(DemoHost host)
    {
        using var client = host.Client(host.Owner);
        await CheckOffline();
        await CheckAccount(client.BaseAddress!);
        var api = new TaskApi(client);
        var profile = new Profile(host.Owner, "测试用户", null, "Asia/Shanghai", null, 1);
        var store = new SessionStore(new Uri($"https://{host.Owner:N}.invalid"));
        var session = new LoginSession(client.DefaultRequestHeaders.Authorization!.Parameter!, DateTime.UtcNow.AddMinutes(10), profile);
        try
        {
            if (!store.Write(session) || store.Read() != session)
                throw new InvalidOperationException("Windows 会话加密读写失败");
        }
        finally { store.Write(null); }
        if (store.Read() != null) throw new InvalidOperationException("会话未清除");
        var shell = new MainWindow(client, profile, new InAppOnlyPresenter())
        {
            ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000
        };
        shell.Show();
        await shell.Ready;
        if (shell.Message.Text.Length > 0 || shell.Caption.Text != "今天")
            throw new InvalidOperationException("工作区启动失败 " + shell.Message.Text);
        foreach (var page in new[] { "收件箱", "随时", "即将到来", "截止", "待定", "搜索", "共享项目", "提醒中心", "日历" })
        {
            await shell.Navigate(page);
            if (!shell.Caption.Text.StartsWith(page, StringComparison.Ordinal) || shell.Body.Children.Count == 0)
                throw new InvalidOperationException("无法打开 " + page);
        }
        await SaveForm(shell, "＋ 添加分类", "会议");
        await SaveForm(shell, "＋ 新建待办事项", "项目周会");
        await shell.Navigate("共享项目");
        await SaveForm(shell, "＋ 创建共享项目", "冲刺小组");
        await SaveForm(shell, "＋ 发布日程", "团队复盘");
        var detail = await api.Read<ProjectDetail>($"projects/{host.Project}");
        var course = (await api.Read<TaskPage<TagRow>>("tags")).Items.Single();
        foreach (var name in new[] { "整理需求变更记录", "检查共享日程权限", "准备课程演示", "更新部署说明", "确认演示时间", "整理测试报告", "整理用户访谈资料" })
        {
            var task = await api.Send<TaskRow>(HttpMethod.Post, "tasks", new { title = name, projectId = host.Project,
                tagIds = name.Contains("准备") || name.Contains("测试") ? new[] { course.Id } : Array.Empty<Guid>(),
                note = name.Contains("资料") ? "访谈纪要" : null,
                dueDate = name.Contains("时间") ? DateOnly.FromDateTime(DateTime.Today.AddDays(1)) : (DateOnly?)null,
                headingId = name.StartsWith("整") ? (Guid?)null : detail.Headings.First().Id });
            if (name.Contains("变更") || name.Contains("权限"))
                await api.Send<object>(HttpMethod.Put, $"tasks/{task.Id}/completion", new { completed = true });
        }
        // UC27：搜索页接入 /api/v1/search（本人任务命中 + 快捷词「明天」跳转）
        await shell.Navigate("搜索");
        var searchField = Find<TextBox>(shell.Body).First();
        searchField.Text = "演示";
        Find<Button>(shell.Body).First(b => b.Content as string == "搜索").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; i < 400 && shell.IsWorking; i++) await Task.Delay(25);
        if (shell.Message.Text.Length > 0 || !Find<TextBlock>(shell.Body).Any(t => t.Text.Contains("准备演示材料")))
            throw new InvalidOperationException("搜索未返回本人任务 " + shell.Message.Text);
        await shell.Navigate("搜索");
        Find<TextBox>(shell.Body).First().Text = "明天";
        Find<Button>(shell.Body).First(b => b.Content as string == "搜索").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; i < 400 && shell.IsWorking; i++) await Task.Delay(25);
        if (shell.Caption.Text != "即将到来")
            throw new InvalidOperationException("搜索快捷词「明天」未跳转即将到来：" + shell.Caption.Text);

        // UC26：截止视图来自 GET /api/v1/views/deadlines（有截止日期的未完成任务）
        await shell.Navigate("截止");
        shell.UpdateLayout();
        if (shell.Caption.Text != "截止" || shell.Message.Text.Length > 0)
            throw new InvalidOperationException("截止视图未加载 " + shell.Message.Text);
        if (!Find<TextBlock>(shell.Body).Any(t => t.Text.Contains("确认演示时间")))
            throw new InvalidOperationException("截止视图缺少有截止日期的任务");

        await shell.Navigate("项目", host.Project);
        shell.UpdateLayout();
        if (shell.Caption.Text != "软件工程") throw new InvalidOperationException("个人项目未加载");
        var check = Find<CheckBox>(shell.Body).First(c => c.IsChecked == false);
        check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        for (int i = 0; i < 200 && shell.IsWorking; i++) await Task.Delay(25);
        await shell.Navigate("日志簿");
        if (Find<CheckBox>(shell.Body).Count(c => c.IsChecked == true) != 3)
            throw new InvalidOperationException("完成任务后日志簿未更新 " + shell.Message.Text);
        var edit = new TaskWorkspace();
        await edit.OpenAsync(client, host.Project, null, DateTime.Today, false);
        if (edit.Project.SelectedValue is not Guid id || id != host.Project || edit.TaskTitle.Text != "")
            throw new InvalidOperationException("新任务没有继承项目");
        edit.TaskTitle.Text = "验证编辑器保存";
        var editor = new Window { Content = edit, ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000 };
        editor.Show();
        // UC28：自然语言日期解析（两周后 → 今天 + 14 天）
        edit.NaturalDate.Text = "两周后";
        Find<Button>(edit).Single(b => b.Tag as string == "parseDate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; i < 200 && !edit.IsEnabled; i++) await Task.Delay(25);
        if (edit.Planned.SelectedDate?.Date != DateTime.Today.AddDays(14).Date)
            throw new InvalidOperationException("自然语言日期未回填计划日期 " + edit.DateHint.Text);
        Find<Button>(edit).Single(b => b.Tag as string == "save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; i < 200 && !edit.IsEnabled; i++) await Task.Delay(25);
        var saved = await api.Read<TaskPage<TaskRow>>($"tasks?projectId={host.Project}");
        if (!saved.Items.Any(t => t.Title == "验证编辑器保存"))
            throw new InvalidOperationException("任务未保存 " + edit.Feedback.Text);
        editor.Close();
        shell.Close();
    }

    private static async Task CheckOffline()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var profile = new Profile(Guid.Empty, "本机用户", null, TimeZoneInfo.Local.Id, null, 1);
            using var client = new HttpClient(new LocalWorkspace(Path.Combine(directory.FullName, "personal.db"),
                profile.Id, profile.TimeZone)) { BaseAddress = new Uri("https://offline.invalid") };
            var shell = new MainWindow(client, profile, new InAppOnlyPresenter(), offline: true)
            {
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000
            };
            shell.Show();
            try
            {
                await shell.Ready;
                if (shell.Message.Text.Length > 0 || shell.Caption.Text != "今天" ||
                    Find<Button>(shell.Side).Any(b => b.ToolTip as string == "共享项目"))
                    throw new InvalidOperationException("离线工作区加载失败 " + shell.Message.Text);
                await shell.Navigate("日历");
                await SaveForm(shell, "＋ 新建待办事项", "离线日程");
            }
            finally { shell.Close(); }
        }
        finally { directory.Delete(true); }
    }

    private static async Task CheckAccount(Uri server)
    {
        AccountWindow Open()
        {
            var login = new AccountWindow(server, new InAppOnlyPresenter())
            {
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000
            };
            login.WorkspaceCreated += window =>
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -10000;
                window.ShowInTaskbar = window.ShowActivated = false;
            };
            login.Show();
            return login;
        }
        var account = Open();
        account.Switch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var password = Guid.NewGuid().ToString("N");
        async Task Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 400 && !account.Forms.IsEnabled; i++) await Task.Delay(25);
            if (account.Notice.Text != "" || !account.Forms.IsEnabled)
                throw new InvalidOperationException("账户操作失败 " + account.Notice.Text);
        }
        for (int i = 0; i < 2; i++)
        {
            account.Username.Text = "workspace_user";
            account.Remember.IsChecked = i == 0;
            account.Secret.Password = password;
            await Click(account.Submit);
            var window = Application.Current.Windows.OfType<MainWindow>().Single();
            await window.Ready;
            if (window.Caption.Text != "今天" || account.IsVisible)
                throw new InvalidOperationException("登录后未进入工作区 " + window.Message.Text);
            if (i == 0)
            {
                window.Close();
                account = Open();
                for (int n = 0; n < 400 && account.IsVisible; n++) await Task.Delay(25);
                window = Application.Current.Windows.OfType<MainWindow>().Single();
                await window.Ready;
                if (window.Caption.Text != "今天") throw new InvalidOperationException("登录恢复失败");
            }
            await Click(window.SettingsButton);
            await Click(account.SignOut);
            if (window.IsVisible || !account.IsVisible || !account.Credentials.IsVisible)
                throw new InvalidOperationException("退出后没有返回登录页");
        }
        account.Close();
    }

    private static async Task SaveForm(MainWindow shell, string button, string value)
    {
        var open = Find<Button>(shell.Body).First(b => b.Content as string == button);
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        string? problem = null;
        timeout.Tick += (_, _) =>
        {
            timeout.Stop();
            foreach (Window window in shell.OwnedWindows)
            {
                problem = string.Join(" ", Find<TextBlock>((DependencyObject)window.Content).Select(t => t.Text));
                window.Close();
            }
        };
        timeout.Start();
        var fill = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        fill.Tick += async (_, _) =>
        {
            if (shell.OwnedWindows.Count == 0) return;
            fill.Stop();
            var dialog = shell.OwnedWindows.Cast<Window>().Single();
            var root = (DependencyObject)dialog.Content;
            if (root is TaskWorkspace ws)
            {
                ws.TaskTitle.Text = value;
                Find<Button>(ws).Single(b => b.Tag as string == "save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 200 && !ws.IsEnabled; i++) await Task.Delay(25);
                dialog.Close();
                return;
            }
            Find<TextBox>(root).First().Text = value;
            Find<Button>(root).Single(b => b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        fill.Start();
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for (int i = 0; i < 400 && shell.IsWorking; i++) await Task.Delay(25);
        timeout.Stop();
        fill.Stop();
        var content = Find<TextBlock>(shell.Body).Select(t => t.Text)
            .Concat(Find<Button>(shell.Body).Select(b => b.Content as string));
        if (problem != null || !content.Contains(value))
            throw new InvalidOperationException($"表单保存失败 {button} {problem} {shell.Message.Text}");
    }
}
