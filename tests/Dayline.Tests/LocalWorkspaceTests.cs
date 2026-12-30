using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using Dayline.Local;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Dayline.Tests;

public class LocalWorkspaceTests
{
    [Fact]
    public async Task TodoTimesChecklistAndRecurrenceRoundTrip()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var client = new HttpClient(new LocalWorkspace(Path.Combine(directory.FullName, "personal.db"),
                Guid.Empty, "Asia/Shanghai")) { BaseAddress = new Uri("https://example.invalid/api/v1/") };
            async Task<JsonElement> Create(object body)
            {
                var response = await client.PostAsJsonAsync("tasks", body);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<JsonElement>();
            }
            var date = new DateOnly(2090, 3, 1);
            var dueOnly = await Create(new { title = "due", dueDate = date, dueTime = "09:03" });
            Assert.Equal(JsonValueKind.Null, dueOnly.GetProperty("plannedDate").ValueKind);
            Assert.Equal("09:03:00", dueOnly.GetProperty("dueTime").GetString());
            var startOnly = await Create(new { title = "start", plannedDate = date, startTime = "08:15" });
            Assert.Equal(JsonValueKind.Null, startOnly.GetProperty("dueDate").ValueKind);
            foreach (var bad in new object[] {
                new { title = "test", startTime = "10:15" },
                new { title = "test", dueDate = date, dueTime = "25:00" },
                new { title = "test", plannedDate = date, startTime = "13:00", dueDate = date, dueTime = "12:59" }
            })
                Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsJsonAsync("tasks", bad)).StatusCode);
            var item = await Create(new
            {
                title = "night", plannedDate = date, dueDate = date.AddDays(1), startTime = "23:15", dueTime = "00:25",
                checklist = new[] { new { content = "prepare", isChecked = true } }
            });
            var path = "tasks/" + item.GetProperty("id").GetGuid();
            (await client.PutAsJsonAsync(path + "/recurrence", new { frequency = "WEEKLY", intervalCount = 1, startDate = date })).EnsureSuccessStatusCode();
            var completed = await client.PutAsJsonAsync(path + "/completion", new { completed = true });
            completed.EnsureSuccessStatusCode();
            var nextId = (await completed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nextInstanceId").GetGuid();
            var next = await client.GetFromJsonAsync<JsonElement>("tasks/" + nextId);
            Assert.Equal("2090-03-09", next.GetProperty("dueDate").GetString());
            Assert.Equal("23:15:00", next.GetProperty("startTime").GetString());
            Assert.Equal("00:25:00", next.GetProperty("dueTime").GetString());
            Assert.False(next.GetProperty("checklist")[0].GetProperty("isChecked").GetBoolean());
            using var patch = new HttpRequestMessage(HttpMethod.Patch, "tasks/" + nextId)
                { Content = JsonContent.Create(new { isAllDay = true }) };
            patch.Headers.IfMatch.ParseAdd($"\"{next.GetProperty("version").GetInt64()}\"");
            (await client.SendAsync(patch)).EnsureSuccessStatusCode();
            var allDay = await client.GetFromJsonAsync<JsonElement>("tasks/" + nextId);
            Assert.True(allDay.GetProperty("isAllDay").GetBoolean());
            Assert.Equal(JsonValueKind.Null, allDay.GetProperty("startTime").ValueKind);
            Assert.Equal(JsonValueKind.Null, allDay.GetProperty("dueTime").ValueKind);
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public async Task UpgradeImportsLegacyScheduleOnceAndKeepsReminder()
    {
        var directory = Directory.CreateTempSubdirectory();
        var file = Path.Combine(directory.FullName, "personal.db");
        HttpClient Open() => new(new LocalWorkspace(file, Guid.Empty, "Asia/Shanghai"))
            { BaseAddress = new Uri("https://example.invalid/api/v1/") };
        try
        {
            Guid id;
            using (var client = Open())
            {
                var start = new DateTimeOffset(2090, 3, 1, 23, 45, 0, TimeSpan.FromHours(8));
                var result = await client.PostAsJsonAsync("personal-schedules", new
                    { title = "legacy", startAt = start, endAt = start.AddHours(1), description = "notes" });
                id = (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
                (await client.PostAsJsonAsync($"personal-schedules/{id}/reminders",
                    new { remindAt = start.AddMinutes(-10) })).EnsureSuccessStatusCode();
                (await client.PostAsJsonAsync("tasks", new { title = "original" })).EnsureSuccessStatusCode();
            }
            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    DELETE FROM Task WHERE Title = 'legacy';
                    ALTER TABLE Task DROP COLUMN StartTime;
                    ALTER TABLE Task DROP COLUMN DueTime;
                    ALTER TABLE Task DROP COLUMN IsAllDay;
                    ALTER TABLE Task DROP COLUMN CategoryId;
                    """;
                command.ExecuteNonQuery();
            }
            for (int i = 0; i < 2; i++)
            {
                using var client = Open();
                var items = (await client.GetFromJsonAsync<JsonElement>("tasks")).GetProperty("items");
                Assert.Equal(2, items.GetArrayLength());
                var todo = items.EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
                Assert.Equal("notes", todo.GetProperty("note").GetString());
                Assert.Equal("23:45:00", todo.GetProperty("startTime").GetString());
                Assert.Equal("2090-03-02", todo.GetProperty("dueDate").GetString());
                var reminders = await client.GetFromJsonAsync<JsonElement>($"personal-schedules/{id}/reminders");
                Assert.Single(reminders.GetProperty("items").EnumerateArray());
            }
        }
        finally { directory.Delete(true); }
    }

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
            Assert.Equal(3, items.GetArrayLength());
            Assert.Equal(2, items.EnumerateArray().Count(item => item.GetProperty("title").GetString() == "persisted"));
            Assert.Single(items.EnumerateArray(), item => item.GetProperty("title").GetString() == "appointment");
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
