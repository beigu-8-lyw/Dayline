using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dayline.Notifications;

/// <summary>UC45 领取接口的客户端来源（POST /api/v1/reminders/claim）。</summary>
public interface IReminderClaimSource
{
    Task<IReadOnlyList<ClaimedReminder>> ClaimAsync(CancellationToken cancellationToken = default);
}

/// <summary>用已带会话认证的 HttpClient 调用领取接口。</summary>
public sealed class HttpReminderClaimSource : IReminderClaimSource
{
    private readonly HttpClient _http;
    public HttpReminderClaimSource(HttpClient http) => _http = http;

    private sealed record ClaimPage(List<ClaimedReminder>? Items);

    public async Task<IReadOnlyList<ClaimedReminder>> ClaimAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsync("/api/v1/reminders/claim", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
        var page = await response.Content.ReadFromJsonAsync<ClaimPage>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
        return page?.Items ?? new List<ClaimedReminder>();
    }
}
