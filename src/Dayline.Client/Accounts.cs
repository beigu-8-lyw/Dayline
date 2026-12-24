using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dayline.Client;

public sealed record Profile(Guid Id, string DisplayName, string? Email, string TimeZone, string? LoginName, long Version);
public sealed record LoginSession(string SessionToken, DateTime ExpiresAt, Profile User);
public sealed record Device(Guid Id, string? DeviceName, DateTime CreatedAt, bool IsCurrent)
{
    public string Label => (string.IsNullOrWhiteSpace(DeviceName) ? "未知设备" : DeviceName)
        + (IsCurrent ? "（当前设备）" : "");
    public string LoginTime => DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

public sealed partial class DaylineApiClient
{
    public Task<LoginSession> AuthenticateAsync(bool register, string loginName, string password)
        => SendAccountAsync<LoginSession>(HttpMethod.Post, register ? "accounts" : "sessions/password",
            body: new { loginName, password, deviceName = Environment.MachineName });

    /// <summary>预留第三方登录会话交换客户端接口（对应 POST /api/v1/sessions/external）。</summary>
    public Task<LoginSession> AuthenticateExternalAsync(string provider, string externalToken)
        => SendAccountAsync<LoginSession>(HttpMethod.Post, "sessions/external",
            body: new { provider, externalToken, deviceName = Environment.MachineName });

    public Task<Profile> GetProfileAsync(string token)
        => SendAccountAsync<Profile>(HttpMethod.Get, "me", token);

    public Task<Profile> UpdateProfileAsync(string token, string displayName, string timeZone, long version)
        => SendAccountAsync<Profile>(HttpMethod.Patch, "me", token, new { displayName, timeZone }, version);

    public Task<Device[]> GetDevicesAsync(string token)
        => SendAccountAsync<Device[]>(HttpMethod.Get, "sessions", token);

    public Task LogoutAsync(string token, Guid? device = null)
        => SendAccountAsync<object>(HttpMethod.Delete, $"sessions/{device?.ToString() ?? "current"}", token);

    private async Task<T> SendAccountAsync<T>(HttpMethod method, string path, string? token = null,
        object? body = null, long? version = null)
    {
        using var request = new HttpRequestMessage(method, "/api/v1/" + path);
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        if (version != null) request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        using var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode == HttpStatusCode.TooManyRequests
                ? "尝试次数过多，请稍后再试。" : "请求失败，请稍后重试。";
            if (response.Content.Headers.ContentType?.MediaType == "application/json")
            {
                var error = await response.Content.ReadFromJsonAsync<JsonElement>();
                if (error.TryGetProperty("message", out var detail)) message = detail.GetString() ?? message;
            }
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        if (response.StatusCode == HttpStatusCode.NoContent) return default!;
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new JsonException();
    }
}
