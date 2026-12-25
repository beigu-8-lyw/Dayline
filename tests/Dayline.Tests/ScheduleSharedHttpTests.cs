using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dayline.Demo;
using Xunit;

namespace Dayline.Tests;

/// <summary>
/// 個人日程、分類、提醒與共享協作的 HTTP 層端到端測試
/// （UC20–UC24、UC43–UC46、UC31–UC39 的路由、認證、ETag/If-Match、狀態碼）。
/// 服務層行為已由 PersonalScheduleServiceTests / ReminderServiceTests /
/// SharedScheduleServiceTests / SharedProjectServiceTests 覆蓋；這裡驗證 HTTP 契約。
/// </summary>
public class ScheduleSharedHttpTests
{
    private static async Task<JsonElement> Json(HttpResponseMessage res)
        => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static string Etag(HttpResponseMessage res)
    {
        Assert.True(res.Headers.TryGetValues("ETag", out var values), "response 缺少 ETag 標頭");
        return values.Single();
    }

    // ---------- 個人日程 UC20–UC24 ----------

    [Fact]
    public async Task 未認證訪問個人日程與分類與提醒返回401()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var anon = new HttpClient { BaseAddress = host.Client(host.Owner).BaseAddress };
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/personal-schedules?date=2026-12-26")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/schedule-categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync("/api/v1/reminders/claim", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/shared-projects")).StatusCode);
    }

    [Fact]
    public async Task 個人日程建立返回201與ETag_列表按日期返回_詳情與更新與刪除()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var other = host.Client(host.Partner);
        var date = "2026-12-26";

        var created = await owner.PostAsJsonAsync("/api/v1/personal-schedules", new
        {
            title = "週會", startAt = "2026-12-26T10:00:00+08:00", endAt = "2026-12-26T11:00:00+08:00"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var etag = Etag(created);
        var dto = await Json(created);
        var id = dto.GetProperty("id").GetGuid();
        Assert.Equal(1, dto.GetProperty("version").GetInt64());

        var list = await Json(await owner.GetAsync($"/api/v1/personal-schedules?date={date}&timeZone=Asia/Shanghai"));
        Assert.Contains(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == id);
        // 他人看不到（404）
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/personal-schedules/{id}")).StatusCode);

        var detail = await owner.GetAsync($"/api/v1/personal-schedules/{id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(etag, Etag(detail));

        // 舊 If-Match → 412
        var stale = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/personal-schedules/{id}")
        {
            Content = JsonContent.Create(new { title = "改" })
        };
        stale.Headers.TryAddWithoutValidation("If-Match", "\"0\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await owner.SendAsync(stale)).StatusCode);

        var patched = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/personal-schedules/{id}")
        {
            Content = JsonContent.Create(new { title = "改" })
        };
        patched.Headers.TryAddWithoutValidation("If-Match", etag);
        var patchedRes = await owner.SendAsync(patched);
        Assert.Equal(HttpStatusCode.OK, patchedRes.StatusCode);
        var patchedDto = await Json(patchedRes);
        Assert.Equal("改", patchedDto.GetProperty("title").GetString());
        Assert.Equal(2, patchedDto.GetProperty("version").GetInt64());

        var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/personal-schedules/{id}");
        delete.Headers.TryAddWithoutValidation("If-Match", Etag(patchedRes));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SendAsync(delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/personal-schedules/{id}")).StatusCode);
    }

    [Fact]
    public async Task 個人日程非法時段返回422且查詢缺date返回422()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var bad = await owner.PostAsJsonAsync("/api/v1/personal-schedules", new
        {
            title = "倒轉", startAt = "2026-12-26T11:00:00+08:00", endAt = "2026-12-26T10:00:00+08:00"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.GetAsync("/api/v1/personal-schedules")).StatusCode);
    }

    [Fact]
    public async Task 個人日程完成與取消完成()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var created = await owner.PostAsJsonAsync("/api/v1/personal-schedules", new
        {
            title = "完成測試", startAt = "2026-12-26T10:00:00+08:00", endAt = "2026-12-26T11:00:00+08:00"
        });
        var id = (await Json(created)).GetProperty("id").GetGuid();
        var completed = await owner.PutAsJsonAsync($"/api/v1/personal-schedules/{id}/completion", new { completed = true });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.NotNull((await Json(completed)).GetProperty("completedAt").GetString());
        var reopened = await owner.PutAsJsonAsync($"/api/v1/personal-schedules/{id}/completion", new { completed = false });
        Assert.Equal(JsonValueKind.Null, (await Json(reopened)).GetProperty("completedAt").ValueKind);
    }

    // ---------- 分類 UC43 ----------

    [Fact]
    public async Task 分類建立列表更新刪除()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var created = await owner.PostAsJsonAsync("/api/v1/schedule-categories", new { name = "會議", color = "#FF0000", sortOrder = 1 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Json(created)).GetProperty("id").GetGuid();

        var list = await Json(await owner.GetAsync("/api/v1/schedule-categories"));
        Assert.Contains(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("name").GetString() == "會議");

        var renamed = await owner.PatchAsJsonAsync($"/api/v1/schedule-categories/{id}", new { name = "會議2", color = "#00FF00", sortOrder = 2 });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("會議2", (await Json(renamed)).GetProperty("name").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/schedule-categories/{id}")).StatusCode);
        var after = await Json(await owner.GetAsync("/api/v1/schedule-categories"));
        Assert.DoesNotContain(after.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == id);
    }

    // ---------- 提醒 UC44–UC46 ----------

    [Fact]
    public async Task 提醒建立與領取與刪除()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var created = await owner.PostAsJsonAsync("/api/v1/personal-schedules", new
        {
            title = "提醒測試", startAt = DateTimeOffset.UtcNow.AddHours(2), endAt = DateTimeOffset.UtcNow.AddHours(3)
        });
        var scheduleId = (await Json(created)).GetProperty("id").GetGuid();

        var remindAt = DateTimeOffset.UtcNow.AddMinutes(30);
        var reminder = await owner.PostAsJsonAsync($"/api/v1/personal-schedules/{scheduleId}/reminders",
            new { remindAt });
        Assert.True(reminder.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, $"got {(int)reminder.StatusCode}");
        var reminderId = (await Json(reminder)).GetProperty("id").GetGuid();

        var pending = await Json(await owner.GetAsync($"/api/v1/personal-schedules/{scheduleId}/reminders"));
        Assert.Contains(pending.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == reminderId);

        // 未到期 → claim 為空
        var claim = await Json(await owner.PostAsync("/api/v1/reminders/claim", null));
        Assert.DoesNotContain(claim.GetProperty("items").EnumerateArray(), i => i.GetProperty("reminderId").GetGuid() == reminderId);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/reminders/{reminderId}")).StatusCode);
        var after = await Json(await owner.GetAsync($"/api/v1/personal-schedules/{scheduleId}/reminders"));
        Assert.DoesNotContain(after.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == reminderId);
    }

    [Fact]
    public async Task 种子提醒可被本人領取且第二次為空()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);

        // DemoHost 种子：ReminderScheduleId 的提醒 1 分钟前到期 → 可领取
        var claim = await Json(await owner.PostAsync("/api/v1/reminders/claim", null));
        var items = claim.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, i => i.GetProperty("scheduleId").GetGuid() == host.ReminderScheduleId);

        var again = await Json(await owner.PostAsync("/api/v1/reminders/claim", null));
        Assert.DoesNotContain(again.GetProperty("items").EnumerateArray(), i => i.GetProperty("scheduleId").GetGuid() == host.ReminderScheduleId);

        // 他人的 claim 看不到 owner 的提醒
        var other = await Json(await partner.PostAsync("/api/v1/reminders/claim", null));
        Assert.Equal(0, other.GetProperty("items").GetArrayLength());
    }

    // ---------- 共享專案與邀請 UC31–UC33 ----------

    private static async Task<Guid> SeedSharedProjectId(HttpClient client)
    {
        var json = await Json(await client.GetAsync("/api/v1/shared-projects"));
        return json.GetProperty("items").EnumerateArray()
            .Single(p => p.GetProperty("title").GetString() == "课程设计")
            .GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task 共享專案列表含種子專案_成員與排程可見()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);

        var projects = await Json(await owner.GetAsync("/api/v1/shared-projects"));
        Assert.Contains(projects.GetProperty("items").EnumerateArray(), p => p.GetProperty("title").GetString() == "课程设计");

        var sharedId = await SeedSharedProjectId(owner);
        var members = await owner.GetAsync($"/api/v1/shared-projects/{sharedId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        var memberItems = (await Json(members)).GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(memberItems, m => m.GetProperty("userId").GetGuid() == host.Owner);
        Assert.Contains(memberItems, m => m.GetProperty("userId").GetGuid() == host.Partner);

        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/shared-projects/{Guid.NewGuid()}/members")).StatusCode);

        var schedules = await owner.GetAsync($"/api/v1/shared-projects/{sharedId}/schedules");
        Assert.Equal(HttpStatusCode.OK, schedules.StatusCode);
        Assert.Contains((await Json(schedules)).GetProperty("items").EnumerateArray(), s => s.GetProperty("id").GetGuid() == host.Schedule);

        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/shared-projects/{Guid.NewGuid()}/schedules")).StatusCode);
    }

    [Fact]
    public async Task 共享專案建立幂等_同鍵不同標題返回409()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var key = "idem-" + Guid.NewGuid();

        var first = await owner.PostAsync("/api/v1/shared-projects", JsonContent.Create(new { title = "新共享專案" }));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var request1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/shared-projects")
        { Content = JsonContent.Create(new { title = "幂等專案" }) };
        request1.Headers.Add("Idempotency-Key", key);
        var r1 = await owner.SendAsync(request1);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        var p1 = await Json(r1);

        var request2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/shared-projects")
        { Content = JsonContent.Create(new { title = "幂等專案" }) };
        request2.Headers.Add("Idempotency-Key", key);
        var r2 = await owner.SendAsync(request2);
        var p2 = await Json(r2);
        Assert.Equal(p1.GetProperty("id").GetGuid(), p2.GetProperty("id").GetGuid());

        var request3 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/shared-projects")
        { Content = JsonContent.Create(new { title = "不同標題" }) };
        request3.Headers.Add("Idempotency-Key", key);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.SendAsync(request3)).StatusCode);
    }

    [Fact]
    public async Task 共享日程發布幂等_他人可見()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);
        var sharedId = await SeedSharedProjectId(owner);
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var body = new
        {
            title = "發布測試", startAt = start, endAt = start.AddHours(1), scope = "ALL_MEMBERS", recipientIds = Array.Empty<Guid>()
        };
        var key = "sched-" + Guid.NewGuid();

        var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/shared-projects/{sharedId}/schedules")
        { Content = JsonContent.Create(body) };
        req1.Headers.Add("Idempotency-Key", key);
        var r1 = await owner.SendAsync(req1);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        var s1 = await Json(r1);
        var id1 = s1.GetProperty("id").GetGuid();
        Assert.Equal("PUBLISHED", s1.GetProperty("status").GetString());

        // 同鍵同摘要 → 回同一個 id（幂等）
        var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/shared-projects/{sharedId}/schedules")
        { Content = JsonContent.Create(body) };
        req2.Headers.Add("Idempotency-Key", key);
        var r2 = await owner.SendAsync(req2);
        Assert.True(r2.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, $"got {r2.StatusCode}");
        Assert.Equal(id1, (await Json(r2)).GetProperty("id").GetGuid());

        // 同鍵不同摘要 → 409
        var req3 = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/shared-projects/{sharedId}/schedules")
        { Content = JsonContent.Create(new { title = "不同標題", startAt = start, endAt = start.AddHours(1), scope = "ALL_MEMBERS", recipientIds = Array.Empty<Guid>() }) };
        req3.Headers.Add("Idempotency-Key", key);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.SendAsync(req3)).StatusCode);

        // 全體成員 partner 可見
        Assert.Equal(HttpStatusCode.OK, (await partner.GetAsync($"/api/v1/shared-schedules/{id1}")).StatusCode);

        // 非成員（新註冊帳號）看不到 → 404
        using var stranger = new HttpClient { BaseAddress = host.Client(host.Owner).BaseAddress };
        var registered = await stranger.PostAsJsonAsync("/api/v1/accounts",
            new { loginName = "stranger" + Guid.NewGuid().ToString("N")[..8], password = "StrangerPass123" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var token = (await Json(registered)).GetProperty("sessionToken").GetString();
        stranger.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/v1/shared-schedules/{id1}")).StatusCode);
    }

    [Fact]
    public async Task 共享日程詳情與版本衝突()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);
        var path = $"/api/v1/shared-schedules/{host.Schedule}";

        var detail = await owner.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var etag = Etag(detail);

        var patch = new HttpRequestMessage(HttpMethod.Patch, path)
        { Content = JsonContent.Create(new { title = "HTTP 改名" }) };
        patch.Headers.TryAddWithoutValidation("If-Match", etag);
        var patched = await owner.SendAsync(patch);
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);

        // 舊 ETag → 412
        var stale = new HttpRequestMessage(HttpMethod.Patch, path)
        { Content = JsonContent.Create(new { title = "過期" }) };
        stale.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await partner.SendAsync(stale)).StatusCode);
    }

    [Fact]
    public async Task 邀請流程_接受後成為成員()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);
        var shared = host.Schedule;

        // 邀請 partner 到新建共享專案
        var created = await owner.PostAsync("/api/v1/shared-projects", JsonContent.Create(new { title = "邀請測試" }));
        var projectId = (await Json(created)).GetProperty("id").GetGuid();

        var invite = await owner.PostAsJsonAsync($"/api/v1/shared-projects/{projectId}/invitations", new { inviteeId = host.Partner });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var inv = await Json(invite);
        var invId = inv.GetProperty("id").GetGuid();

        // 被邀請人看到自己的待接受邀請
        var mine = await Json(await partner.GetAsync("/api/v1/me/invitations"));
        Assert.Contains(mine.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == invId);

        // 接受後成為成員
        var accept = await partner.PutAsync($"/api/v1/invitations/{invId}/acceptance", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var members = await Json(await owner.GetAsync($"/api/v1/shared-projects/{projectId}/members"));
        Assert.Contains(members.GetProperty("items").EnumerateArray(), m => m.GetProperty("userId").GetGuid() == host.Partner);

        // 重複接受不產生第二條關係（冪等）
        var again = await partner.PutAsync($"/api/v1/invitations/{invId}/acceptance", null);
        Assert.True(again.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict);
        var members2 = await Json(await owner.GetAsync($"/api/v1/shared-projects/{projectId}/members"));
        Assert.Equal(members.GetProperty("items").GetArrayLength(), members2.GetProperty("items").GetArrayLength());
    }
}
