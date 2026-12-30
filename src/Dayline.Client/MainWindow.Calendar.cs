using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dayline.Client;

public partial class MainWindow
{
    private record Appointment(Guid Id, string Title, DateTime StartAt, DateTime EndAt, string? Description,
        Guid? CategoryId, DateTime? CompletedAt, long Version);
    private record Category(Guid? Id, string Name, string Color);
    private record Pending(Guid Id, DateTime RemindAt);
    private const string Personal = "personal-schedules";
    private const string Categories = "schedule-categories";

    private async Task<T[]> Items<T>(string route) => (await api.Read<TaskPage<T>>(route)).Items;
    private Task<Appointment[]> Schedules(DateTime date) =>
        Items<Appointment>($"{Personal}?date={date:yyyy-MM-dd}&timeZone={Uri.EscapeDataString(zone.Id)}");

    private static bool Confirm(string text) => MessageBox.Show(text, "Dayline", MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task CalendarPage()
    {
        Subtitle.Text = $"{day:yyyy年M月d日 dddd}    ·    {zone.Id}";
        var pick = new DatePicker { SelectedDate = day, Width = 158, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        async Task Move(DateTime date) { day = date; await Render(); }
        pick.SelectedDateChanged += async (_, _) =>
        {
            if (pick.SelectedDate is DateTime date && day != date) await Run(() => Move(date));
        };
        var prevBtn = ActionButton("‹", () => Move(day.AddDays(-1)), "SecondaryButton");
        var nextBtn = ActionButton("›", () => Move(day.AddDays(1)), "SecondaryButton");
        var todayBtn = ActionButton("今天", () => Move(Today), "SecondaryButton");
        todayBtn.Margin = new Thickness(6, 0, 8, 0);
        var addScheduleBtn = ActionButton("＋ 新建日程", () => EditSchedule(null), "PrimaryButton");
        Line(prevBtn, pick, nextBtn, todayBtn, addScheduleBtn);

        var categories = await Items<Category>(Categories);
        var agenda = await Schedules(day);
        Section("日程");
        if (agenda.Length == 0) Line(Text("这一天没有日程", InkTertiary));
        foreach (var item in agenda) ScheduleLine(item, categories.FirstOrDefault(c => c.Id == item.CategoryId));

        Section("分类");
        foreach (var category in categories)
        {
            var catRow = new DockPanel();
            var deleteBtn = ActionButton("删除", async () =>
            {
                if (!Confirm($"删除分类「{category.Name}」？原有日程将保留。")) return;
                await api.Send<object>(HttpMethod.Delete, $"{Categories}/{category.Id}");
                await Render();
            }, "SmallGhostButton");
            deleteBtn.Foreground = Ink(AccentRed);
            DockPanel.SetDock(deleteBtn, Dock.Right);
            catRow.Children.Add(deleteBtn);

            var editBtn = ActionButton("编辑", () => EditCategory(category), "SmallGhostButton");
            editBtn.Foreground = Ink(InkSecondary);
            editBtn.Margin = new Thickness(0, 0, 4, 0);
            DockPanel.SetDock(editBtn, Dock.Right);
            catRow.Children.Add(editBtn);

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Text("●  ", string.IsNullOrWhiteSpace(category.Color) ? AccentBlue : category.Color, 13));
            left.Children.Add(Text(category.Name, InkPrimary, 14));
            catRow.Children.Add(left);
            Body.Children.Add(CardRow(catRow));
        }
        var addCategoryBtn = ActionButton("＋ 添加分类", () => EditCategory(null), "SecondaryButton");
        addCategoryBtn.Margin = new Thickness(0, 6, 0, 0);
        Line(addCategoryBtn);
    }

    private void ScheduleLine(Appointment item, Category? category = null)
    {
        var path = $"{Personal}/{item.Id}";
        var start = Local(item.StartAt);
        var end = Local(item.EndAt);
        var check = new CheckBox
        {
            IsChecked = item.CompletedAt != null,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            ToolTip = item.CompletedAt == null ? "完成日程" : "撤销完成"
        };
        check.Click += async (_, _) =>
        {
            check.IsChecked = item.CompletedAt != null;
            await Run(async () =>
            {
                await api.Send<object>(HttpMethod.Put, path + "/completion", new { completed = item.CompletedAt == null });
                await Render();
            });
        };
        var range = start.Date == end.Date ? $"{start:HH:mm} – {end:HH:mm}" : $"{start:M/d HH:mm} – {end:M/d HH:mm}";

        var row = new DockPanel();
        var deleteBtn = ActionButton("删除", async () =>
        {
            if (!Confirm($"删除日程「{item.Title}」？")) return;
            await api.Send<object>(HttpMethod.Delete, path, version: item.Version);
            await Render();
        }, "SmallGhostButton");
        deleteBtn.Foreground = Ink(AccentRed);
        DockPanel.SetDock(deleteBtn, Dock.Right);
        row.Children.Add(deleteBtn);

        var remindBtn = ActionButton("提醒", () => ManageReminders(item), "SmallGhostButton");
        remindBtn.Foreground = Ink(InkSecondary);
        remindBtn.Margin = new Thickness(0, 0, 4, 0);
        DockPanel.SetDock(remindBtn, Dock.Right);
        row.Children.Add(remindBtn);

        var info = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(check);
        info.Children.Add(Pill(range, InkSecondary, SurfaceSecondary, new Thickness(0, 0, 8, 0)));
        var titleBlock = Text(item.Title, item.CompletedAt != null ? InkTertiary : InkPrimary, 14);
        if (item.CompletedAt != null) titleBlock.TextDecorations = TextDecorations.Strikethrough;
        var open = ActionButton(titleBlock, () => EditSchedule(item), "SmallGhostButton");
        open.MaxWidth = 340;
        open.ToolTip = item.Description;
        info.Children.Add(open);
        if (!string.IsNullOrWhiteSpace(category?.Name))
        {
            var catColor = string.IsNullOrWhiteSpace(category.Color) ? InkSecondary : category.Color;
            info.Children.Add(Pill(category.Name, catColor, SurfaceSidebar, new Thickness(8, 0, 0, 0)));
        }
        row.Children.Add(info);
        Body.Children.Add(CardRow(row));
    }

    private async Task ManageReminders(Appointment item)
    {
        var path = $"{Personal}/{item.Id}/reminders";
        var panel = new StackPanel();
        var minutes = new TextBox { Text = "15", Width = 76, Margin = new Thickness(6, 0, 6, 0) };
        var error = Text("", AccentRed, 12.5);
        error.Margin = new Thickness(0, 8, 0, 0);
        var dialog = Dialog("日程提醒", panel);
        async Task Reload()
        {
            var pending = await Items<Pending>(path);
            panel.Children.Clear();
            var title = Text(item.Title, InkPrimary, 19);
            title.FontWeight = FontWeights.SemiBold;
            panel.Children.Add(title);
            var sub = Text($"开始时间  {Local(item.StartAt):M月d日 HH:mm}  ·  {zone.Id}", InkSecondary, 13);
            sub.Margin = new Thickness(0, 6, 0, 14);
            panel.Children.Add(sub);
            foreach (var rem in pending)
            {
                var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var cancel = LocalButton("取消提醒", () => api.Send<object>(HttpMethod.Delete, $"reminders/{rem.Id}"), "DangerButton");
                cancel.Padding = new Thickness(10, 4, 10, 4);
                cancel.FontSize = 12.5;
                DockPanel.SetDock(cancel, Dock.Right);
                line.Children.Add(cancel);
                line.Children.Add(Text($"{Local(rem.RemindAt):M月d日 HH:mm}", InkPrimary, 13.5));
                panel.Children.Add(CardRow(line));
            }
            if (pending.Length == 0) panel.Children.Add(Text("没有待发送的提醒", InkTertiary, 13));
            if (item.CompletedAt == null && item.StartAt > DateTime.UtcNow)
            {
                var line = new WrapPanel { Margin = new Thickness(0, 18, 0, 6), VerticalAlignment = VerticalAlignment.Center };
                line.Children.Add(Text("提前", InkSecondary, 13.5));
                line.Children.Add(minutes);
                var unit = Text("分钟", InkSecondary, 13.5);
                unit.Margin = new Thickness(0, 0, 10, 0);
                line.Children.Add(unit);
                line.Children.Add(LocalButton("添加提醒", () =>
                {
                    if (!int.TryParse(minutes.Text, out int n) || n < 0) throw new InvalidOperationException("请输入非负整数。");
                    var remindAt = DateTime.SpecifyKind(item.StartAt, DateTimeKind.Utc).AddMinutes(-n);
                    return api.Send<object>(HttpMethod.Post, path, new { remindAt });
                }, "PrimaryButton"));
                panel.Children.Add(line);
            }
            panel.Children.Add(error);
        }
        Button LocalButton(string label, Func<Task> action, string style = "SecondaryButton")
        {
            var b = new Button { Content = label, Style = StyleOf(style) };
            b.Click += async (_, _) =>
            {
                panel.IsEnabled = false;
                error.Text = "";
                try { await action(); await Reload(); }
                catch (Exception ex) { error.Text = ex.Message; }
                finally { panel.IsEnabled = true; }
            };
            return b;
        }
        await Reload();
        if (IsVisible) dialog.ShowDialog();
    }

    private Task EditCategory(Category? category)
    {
        var name = new TextBox { Text = category?.Name ?? "", MaxLength = 50 };
        var color = new TextBox { Text = category?.Color ?? AccentBlue };
        return Form("日程分类", () => api.Send<object>(category == null ? HttpMethod.Post : HttpMethod.Patch,
            category == null ? Categories : $"{Categories}/{category.Id}", new { name = name.Text, color = color.Text }),
            ("名称", name), ("颜色  #RRGGBB", color));
    }

    private async Task EditSchedule(Appointment? item)
    {
        var categories = await Items<Category>(Categories);
        var type = new ComboBox
        {
            ItemsSource = categories.Prepend(new Category(null, "无分类", "")),
            DisplayMemberPath = "Name",
            SelectedIndex = 0
        };
        if (item?.CategoryId != null) type.SelectedItem = categories.FirstOrDefault(c => c.Id == item.CategoryId);
        var description = new TextBox { Text = item?.Description ?? "", MinHeight = 72, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var start = item == null ? day.AddHours(9) : Local(item.StartAt);
        var end = item == null ? start.AddHours(1) : Local(item.EndAt);
        await TimeForm(item == null ? "新建日程" : "编辑日程", item?.Title ?? "", start, end, async (title, startAt, endAt) =>
        {
            var categoryId = (type.SelectedItem as Category)?.Id;
            await api.Send<Appointment>(item == null ? HttpMethod.Post : HttpMethod.Patch,
                item == null ? Personal : $"{Personal}/{item.Id}",
                new { title, startAt, endAt, description = description.Text, categoryId, clearCategory = categoryId == null }, item?.Version);
            day = Local(startAt.UtcDateTime).Date;
        }, ("分类", type), ("备注", description));
    }

    private Task TimeForm(string heading, string name, DateTime start, DateTime end,
        Func<string, DateTimeOffset, DateTimeOffset, Task> save, params (string, Control)[] extra)
    {
        var title = new TextBox { Text = name, MaxLength = 200 };
        const string format = "yyyy-MM-dd HH:mm";
        var from = new TextBox { Text = start.ToString(format, CultureInfo.InvariantCulture) };
        var to = new TextBox { Text = end.ToString(format, CultureInfo.InvariantCulture) };
        DateTimeOffset Parse(string input)
        {
            if (!DateTime.TryParseExact(input.Trim(), format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || zone.IsInvalidTime(date) || zone.IsAmbiguousTime(date))
                throw new InvalidOperationException("请按 yyyy-MM-dd HH:mm 输入时区内有效且唯一的时间。");
            return new DateTimeOffset(date, zone.GetUtcOffset(date));
        }
        return Form(heading, () =>
        {
            var begin = Parse(from.Text);
            var finish = Parse(to.Text);
            if (finish <= begin) throw new InvalidOperationException("结束时间须晚于开始时间。");
            return save(title.Text.Trim(), begin, finish);
        }, [("标题", title), ($"开始  ·  {zone.Id}", from), ("结束", to), .. extra]);
    }

    private Window Dialog(string title, StackPanel panel)
    {
        var window = new Window
        {
            Title = title,
            Owner = this,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Min(740, SystemParameters.WorkArea.Height),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FontFamily = FontFamily,
            FontSize = 14,
            Background = Ink(SurfaceCanvas),
            Foreground = Ink(InkPrimary),
            UseLayoutRounding = true,
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
        panel.Margin = new Thickness(28, 24, 28, 24);
        window.Resources = Resources;
        return window;
    }

    private async Task Form(string title, Func<Task> save, params (string Caption, Control Input)[] fields)
    {
        if (!IsVisible) return;
        var panel = new StackPanel();
        var window = Dialog(title, panel);
        var error = Text("", AccentRed, 12.5);
        error.Margin = new Thickness(0, 10, 0, 0);
        var heading = Text(title, InkPrimary, 21);
        heading.FontWeight = FontWeights.SemiBold;
        heading.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(heading);
        foreach (var (caption, input) in fields)
        {
            var label = Text(caption, InkSecondary, 12.5);
            label.FontWeight = FontWeights.SemiBold;
            label.Margin = new Thickness(1, 15, 0, 6);
            panel.Children.Add(label);
            panel.Children.Add(input);
        }
        panel.Children.Add(error);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        var cancel = new Button { Content = "取消", IsCancel = true, Style = StyleOf("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var submit = new Button { Content = "保存", IsDefault = true, Style = StyleOf("PrimaryButton") };
        actions.Children.Add(cancel);
        actions.Children.Add(submit);
        panel.Children.Add(actions);
        window.Closing += (_, e) => e.Cancel = !panel.IsEnabled && !lifetime.IsCancellationRequested;
        submit.Click += async (_, _) =>
        {
            panel.IsEnabled = false;
            try
            {
                await save();
                panel.IsEnabled = true;
                if (window.IsVisible) window.DialogResult = true;
            }
            catch (Exception ex) { error.Text = ex.Message; }
            finally { panel.IsEnabled = true; }
        };
        window.Loaded += (_, _) => fields[0].Input.Focus();
        if (window.ShowDialog() == true) await Render();
    }
}
