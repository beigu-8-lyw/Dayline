using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using Dayline.Local;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Dayline.Tests;

public class LocalWorkspaceTests
{
    private sealed class Remote : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
        }
    }

    [Fact]
    public async Task PersonalDataSurvivesRestartAndStaysOffline()
    {
        var directory = Directory.CreateTempSubdirectory();
        var file = Path.Combine(directory.FullName, "personal.db");
        var owner = Guid.Empty;
        HttpClient Open(HttpMessageHandler? remote = null) =>
            new(new LocalWorkspace(file, owner, "Asia/Shanghai", remote)) { BaseAddress = new Uri("https://example.invalid/api/v1/") };
        try
        {
            var start = DateTimeOffset.UtcNow.AddDays(2);
            var remote = new Remote();
            using (var client = Open(remote))
            {
                var result = await client.PostAsJsonAsync("tasks", new { title = "persisted" });
                Assert.Equal(HttpStatusCode.Created, result.StatusCode);
                Assert.NotNull(result.Headers.ETag);
                var taskId = (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
                var yesterday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Asia/Shanghai")).AddDays(-1);
                (await client.PutAsJsonAsync($"tasks/{taskId}/recurrence", new
                {
                    frequency = "DAILY", intervalCount = 1, startDate = yesterday
                })).EnsureSuccessStatusCode();
                (await client.PostAsJsonAsync("projects", new { title = "local project" })).EnsureSuccessStatusCode();
                (await client.PostAsJsonAsync("dates/parse", new { text = "明天" })).EnsureSuccessStatusCode();
                foreach (var route in new[] { "projects", "tags", "views/today", "views/upcoming", "views/deadlines",
                    "views/inbox", "views/anytime", "views/someday", "views/logbook", "schedule-categories", "search?q=persisted" })
                    (await client.GetAsync(route)).EnsureSuccessStatusCode();
                var schedule = await client.PostAsJsonAsync("personal-schedules", new
                {
                    title = "appointment", startAt = start, endAt = start.AddHours(1)
                });
                schedule.EnsureSuccessStatusCode();
                var scheduleId = (await schedule.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
                (await client.PostAsJsonAsync($"personal-schedules/{scheduleId}/reminders",
                    new { remindAt = start.AddMinutes(-30) })).EnsureSuccessStatusCode();
                (await client.PostAsync("reminders/claim", null)).EnsureSuccessStatusCode();
                Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("unknown")).StatusCode);
                Assert.Equal(0, remote.Calls);
                foreach (var route in new[] { "shared-projects", "shared-schedules", "me/invitations", "invitations/123/acceptance" })
                    Assert.Equal(HttpStatusCode.Accepted, (await client.GetAsync(route)).StatusCode);
                Assert.Equal(4, remote.Calls);
            }
            using var offline = Open();
            var items = (await offline.GetFromJsonAsync<JsonElement>("tasks")).GetProperty("items");
            Assert.Equal(2, items.GetArrayLength());
            Assert.All(items.EnumerateArray(), item => Assert.Equal("persisted", item.GetProperty("title").GetString()));
            Assert.Contains("local project", await offline.GetStringAsync("projects"));
            Assert.Contains("appointment", await offline.GetStringAsync($"personal-schedules?date={start:yyyy-MM-dd}&timeZone=UTC"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await offline.GetAsync("shared-projects")).StatusCode);
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public async Task ProductionApiOnlyServesCollaboration()
    {
        using var server = new WebApplicationFactory<Program>();
        using var client = server.CreateClient();
        foreach (var route in new[] { "tasks", "projects", "views/today", "personal-schedules", "schedule-categories", "search", "tags" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/" + route)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/shared-projects")).StatusCode);
    }
}
