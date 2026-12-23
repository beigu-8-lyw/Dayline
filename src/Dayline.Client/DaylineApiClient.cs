using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dayline.Client;

/// <summary>
/// 共享日程与个人日程的客户端契约（设计 §10.1 DaylineApiClient）。
/// 负责携带 Bearer 会话、If-Match 与 Idempotency-Key，并映射 409/412 等错误。
/// </summary>
public sealed partial class DaylineApiClient
{
    private readonly HttpClient _http;
    public DaylineApiClient(HttpClient http) => _http = http;

    /// <summary>个人日程列表（按本地自然日查询）。</summary>
    public async Task<JsonElement> GetPersonalSchedulesAsync(string bearerToken, string date, string timeZone, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/personal-schedules?date={Uri.EscapeDataString(date)}&timeZone={Uri.EscapeDataString(timeZone)}");
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearerToken);
        using var res = await _http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
    }

    /// <summary>发布共享日程：带 Idempotency-Key，超时重试沿用同一键（设计 §10.3）。</summary>
    public async Task<HttpResponseMessage> PublishSharedScheduleAsync(
        string bearerToken, Guid projectId, object body, string idempotencyKey, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/shared-projects/{projectId}/schedules")
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearerToken);
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        return await _http.SendAsync(req, ct);
    }

    /// <summary>修改共享日程：带 If-Match，412 时由 ViewModel 重载最新版本。</summary>
    public async Task<HttpResponseMessage> PatchSharedScheduleAsync(
        string bearerToken, Guid scheduleId, object body, string etag, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/shared-schedules/{scheduleId}")
        {
            Content = JsonContent.Create(body)
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearerToken);
        req.Headers.TryAddWithoutValidation("If-Match", etag);
        return await _http.SendAsync(req, ct);
    }
}
