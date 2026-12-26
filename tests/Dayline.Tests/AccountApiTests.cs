using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dayline.Api.Contracts;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Dayline.Tests;

public class AccountApiTests : IDisposable
{
    [Fact]
    public async Task Health_ReportsConnectedDatabaseWithoutAuthentication()
    {
        var result = await _http.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("ok", result.GetProperty("status").GetString());
    }

    private const string Password = "test-password";
    private const string Api = "/api/v1/";
    private readonly FakeClock _clock = new(DateTimeOffset.UtcNow);
    private readonly WebApplicationFactory<Program> _server;
    private readonly HttpClient _http;

    public AccountApiTests()
    {
        var database = Guid.NewGuid().ToString();
        _server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<DaylineDbContext>>();
                services.AddDbContext<DaylineDbContext>(o => o.UseInMemoryDatabase(database)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
                services.AddSingleton<TimeProvider>(_clock);
            }));
        _http = _server.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _server.Dispose();
    }

    private async Task<AuthSessionResponse> SignIn(string name, bool register = true)
    {
        var response = await _http.PostAsJsonAsync(Api + (register ? "accounts" : "sessions/password"),
            new { loginName = name, password = Password, deviceName = "PC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        var session = (await response.Content.ReadFromJsonAsync<AuthSessionResponse>())!;
        _http.DefaultRequestHeaders.Authorization = new("Bearer", session.SessionToken);
        return session;
    }

    [Fact]
    public async Task SharedProjects_UseSessionOwnerAndRejectRevokedSessions()
    {
        _http.DefaultRequestHeaders.Add("X-Actor-Id", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "shared-projects")).StatusCode);
        await SignIn("alice");
        var created = await _http.PostAsJsonAsync(Api + "shared-projects", new { title = "课程设计" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = await created.Content.ReadFromJsonAsync<JsonElement>();
        var path = Api + "shared-projects/" + project.GetProperty("id").GetGuid() + "/members";
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync(path)).StatusCode);
        (await _http.DeleteAsync(Api + "sessions/current")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(path)).StatusCode);
        await SignIn("bob");
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Registration_ValidatesAndNormalizes_StoresOnlyHashes()
    {
        foreach (var invalid in new[] { new RegisterRequest("a!", Password), new("alice", "short"),
                     new("alice", Password, "Invalid/Zone") })
            Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsJsonAsync(Api + "accounts", invalid)).StatusCode);
        var session = await SignIn(" Alice ");
        Assert.Equal("alice", session.User.DisplayName);
        Assert.Equal(HttpStatusCode.Conflict, (await _http.PostAsJsonAsync(Api + "accounts",
            new RegisterRequest("ALICE", Password))).StatusCode);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
        Assert.NotEqual(Password, db.AppUsers.Single().PasswordHash);
        Assert.Equal(Dayline.Api.Common.ActorContextMiddleware.HashToken(session.SessionToken),
            db.UserSessions.Single().TokenHash);
    }

    [Fact]
    public async Task Login_ReturnsSameErrorAndLimitsAttempts()
    {
        await SignIn("alice");
        foreach (var name in new[] { "alice", "unknown" })
        {
            var res = await _http.PostAsJsonAsync(Api + "sessions/password", new LoginRequest(name, "bad-password"));
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            Assert.Contains("INVALID_CREDENTIALS", await res.Content.ReadAsStringAsync());
        }
        for (var i = 0; i < 10; i++)
        {
            var res = await _http.PostAsJsonAsync(Api + "sessions/password", new LoginRequest(" ALICE ", "bad-password"));
            Assert.Equal(i == 9 ? HttpStatusCode.TooManyRequests : HttpStatusCode.Unauthorized, res.StatusCode);
        }
    }

    [Fact]
    public async Task Profile_RequiresBearerAndVersion_IsolatedAndPersistsAfterLogout()
    {
        _http.DefaultRequestHeaders.Add("X-Actor-Id", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "me/invitations")).StatusCode);
        var first = await SignIn("alice");
        var profile = await _http.GetAsync(Api + "me");
        profile.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync(Api + "me/invitations")).StatusCode);
        var edit = new PatchProfileRequest(" 小林 ", "Asia/Tokyo");
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await _http.PatchAsJsonAsync(Api + "me", edit)).StatusCode);
        _http.DefaultRequestHeaders.IfMatch.Add(profile.Headers.ETag!);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PatchAsJsonAsync(Api + "me", new PatchProfileRequest(" "))).StatusCode);
        var saved = await _http.PatchAsJsonAsync(Api + "me", edit);
        saved.EnsureSuccessStatusCode();
        Assert.NotEqual(profile.Headers.ETag, saved.Headers.ETag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await _http.PatchAsJsonAsync(Api + "me", edit)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync(Api + "sessions/current")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "me")).StatusCode);
        await SignIn("bob");
        Assert.Equal("bob", (await _http.GetFromJsonAsync<UserProfileDto>(Api + "me"))!.DisplayName);
        var again = await SignIn("ALICE", false);
        Assert.Equal(first.User.Id, again.User.Id);
        Assert.Equal("小林", again.User.DisplayName);
        Assert.Equal("Asia/Tokyo", again.User.TimeZone);
    }

    [Fact]
    public async Task Devices_OwnerOnly_RevocationAndExpiry()
    {
        var first = await SignIn("alice");
        var devices = await _http.GetFromJsonAsync<JsonElement[]>(Api + "sessions");
        var device = Assert.Single(devices!);
        Assert.True(device.GetProperty("isCurrent").GetBoolean());
        Assert.False(device.TryGetProperty("tokenHash", out _));
        var path = Api + "sessions/" + device.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await _http.DeleteAsync(path)).StatusCode);
        await SignIn("bob");
        Assert.Equal(HttpStatusCode.NotFound, (await _http.DeleteAsync(path)).StatusCode);
        var second = await SignIn("alice", false);
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync(path)).StatusCode);
        _http.DefaultRequestHeaders.Authorization = new("Bearer", first.SessionToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "me")).StatusCode);
        _http.DefaultRequestHeaders.Authorization = new("Bearer", second.SessionToken);
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync(Api + "me")).StatusCode);
        _clock.Advance(TimeSpan.FromDays(7));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _http.GetAsync(Api + "me")).StatusCode);
    }

    [Fact]
    public async Task ExternalAuth_ReservedEndpointReturns501_AndBindsAuthIdentityWhenProviderRegistered()
    {
        var unconfigured = await _http.PostAsJsonAsync(Api + "sessions/external",
            new ExternalLoginRequest("oauth-demo", "token-1"));
        Assert.Equal(HttpStatusCode.NotImplemented, unconfigured.StatusCode);

        var dbName = Guid.NewGuid().ToString();
        using var customServer = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<DaylineDbContext>>();
                services.AddDbContext<DaylineDbContext>(o => o.UseInMemoryDatabase(dbName));
                services.RemoveAll<IExternalAuthProvider>();
                services.AddScoped<IExternalAuthProvider, StubExternalAuthProvider>();
            }));
        using var client = customServer.CreateClient();

        var bad = await client.PostAsJsonAsync(Api + "sessions/external",
            new ExternalLoginRequest("stub", "invalid"));
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);

        var first = await client.PostAsJsonAsync(Api + "sessions/external",
            new ExternalLoginRequest("stub", "good-token", "Asia/Shanghai", "Surface"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var s1 = (await first.Content.ReadFromJsonAsync<AuthSessionResponse>())!;
        Assert.Equal("External Alice", s1.User.DisplayName);

        var second = await client.PostAsJsonAsync(Api + "sessions/external",
            new ExternalLoginRequest("stub", "good-token", "Asia/Tokyo", "Laptop"));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var s2 = (await second.Content.ReadFromJsonAsync<AuthSessionResponse>())!;
        Assert.Equal(s1.User.Id, s2.User.Id);
    }

    private sealed class StubExternalAuthProvider : IExternalAuthProvider
    {
        public bool IsConfigured => true;

        public Task<ExternalUserPrincipal?> VerifyAsync(string provider, string externalToken, CancellationToken ct = default)
            => Task.FromResult(externalToken == "good-token"
                ? new ExternalUserPrincipal("https://idp.example", "ext-user-1", "External Alice", "alice@example.com")
                : null);
    }
}
