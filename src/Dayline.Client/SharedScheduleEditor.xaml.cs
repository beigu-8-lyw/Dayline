using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace Dayline.Client;

public partial class SharedScheduleEditor : UserControl
{
    private TaskApi api = null!;
    private SharedRow? row;
    private string path = "";
    public event EventHandler? Changed;
    public string ScheduleTitle => TitleField.Text;

    public SharedScheduleEditor()
    {
        InitializeComponent();
        IsEnabled = false;
    }

    private TimeZoneInfo zone = TimeZoneInfo.Local;
    public async Task ConnectAsync(HttpClient http, Guid scheduleId, TimeZoneInfo? displayZone = null)
    {
        zone = displayZone ?? TimeZoneInfo.Local;
        api = new TaskApi(http);
        path = $"shared-schedules/{scheduleId}";
        row = null;
        TitleField.Clear();
        StartAt.Clear();
        EndAt.Clear();
        Status.Text = "";
        await Execute("reload");
    }

    private async void Submit(object sender, RoutedEventArgs e) => await Execute((string)((Button)sender).Tag);

    private async Task Execute(string action)
    {
        IsEnabled = false;
        Notice.Text = "";
        var route = path;
        try
        {
            SharedRow updated;
            if (action == "reload") updated = await api.Read<SharedRow>(route);
            else
            {
                if (row == null) return;
                if (action == "edit")
                {
                    if (!DateTimeOffset.TryParse(StartAt.Text, out var startAt) ||
                        !DateTimeOffset.TryParse(EndAt.Text, out var endAt) || endAt <= startAt)
                        throw new InvalidOperationException("请输入有效时段，结束时间须晚于开始时间");
                    updated = await api.Send<SharedRow>(HttpMethod.Patch, route,
                        new { title = TitleField.Text, startAt, endAt }, row.Version);
                }
                else
                {
                    if (action == "cancellation" && MessageBox.Show($"取消「{row.Title}」？将从所有接收人的有效日程中移除。",
                        "Dayline", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    updated = await api.Send<SharedRow>(HttpMethod.Put, route + "/" + action, version: row.Version);
                }
                Changed?.Invoke(this, EventArgs.Empty);
            }
            if (route != path) return;
            row = updated;
            TitleField.Text = row.Title;
            StartAt.Text = Format(row.StartAt);
            EndAt.Text = Format(row.EndAt);
            Status.Text = row.Status switch { "PUBLISHED" => "已发布", "COMPLETED" => "已完成", _ => "已取消" };
        }
        catch (Exception e) { if (route == path) Notice.Text = e.Message; }
        finally
        {
            if (route == path)
            {
                Save.IsEnabled = Complete.IsEnabled = row?.Status == "PUBLISHED";
                Cancel.IsEnabled = row != null && row.Status != "CANCELLED";
                IsEnabled = true;
            }
        }
    }

    private string Format(DateTime utc) => TimeZoneInfo.ConvertTime(
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), zone).ToString("yyyy-MM-dd HH:mm:ss zzz");
}
