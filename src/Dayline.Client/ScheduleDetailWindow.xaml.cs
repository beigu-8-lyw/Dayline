using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;

namespace Dayline.Client;

/// <summary>UC46：点击通知后打开的目标待办事项详情窗口（GET /api/v1/personal-schedules/{id}）。</summary>
public partial class ScheduleDetailWindow : Window
{
    private readonly HttpClient? _http;
    private readonly Guid _scheduleId;

    private readonly TimeZoneInfo zone;

    public ScheduleDetailWindow(Guid scheduleId, HttpClient? http = null, TimeZoneInfo? displayZone = null)
    {
        InitializeComponent();
        _scheduleId = scheduleId;
        _http = http;
        zone = displayZone ?? TimeZoneInfo.Local;
        Loaded += async (_, _) => await LoadAsync();
    }

    public string LoadedTitle => TitleText.Text;

    private async Task LoadAsync()
    {
        if (_http is null) { Notice.Text = "未提供已认证的客户端。"; return; }
        try
        {
            var dto = await _http.GetFromJsonAsync<JsonElement>($"/api/v1/personal-schedules/{_scheduleId}");
            var title = dto.GetProperty("title").GetString() ?? "";
            DateTime Local(string field) => TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(dto.GetProperty(field).GetDateTime(), DateTimeKind.Utc), zone);
            var start = Local("startAt");
            var end = Local("endAt");
            var completed = dto.TryGetProperty("completedAt", out var c) && c.ValueKind != JsonValueKind.Null;
            TitleText.Text = title;
            TimeText.Text = $"{start:yyyy-MM-dd HH:mm} – {end:yyyy-MM-dd HH:mm}";
            StatusText.Text = completed ? "已完成" : "未完成";
            if (dto.TryGetProperty("description", out var desc) && desc.ValueKind == JsonValueKind.String)
                DescriptionText.Text = desc.GetString() ?? "";
        }
        catch (Exception ex)
        {
            Notice.Text = $"加载待办事项详情失败：{ex.Message}";
        }
    }
}
