using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dayline.Demo;
using Xunit;

namespace Dayline.Tests;

/// <summary>UC27 / UC28 / 智能视图的 HTTP 层端到端（路由、认证、响应形状）。</summary>
public class SearchDateViewHttpTests
{
    private static async Task<JsonElement> Json(HttpResponseMessage res)
        => await res.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task 未认证访问搜索与日期解析与视图返回401()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var anon = new HttpClient { BaseAddress = host.Client(host.Owner).BaseAddress };
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/search?q=x")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/v1/dates/parse", new { text = "明天" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/views/today")).StatusCode);
    }

    [Fact]
    public async Task 搜索本人任务命中他人搜不到()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);

        var res = await owner.GetAsync("/api/v1/search?q=" + Uri.EscapeDataString("演示"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await Json(res);
        Assert.Equal("RESULTS", json.GetProperty("kind").GetString());
        Assert.Contains(json.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("type").GetString() == "task" && i.GetProperty("title").GetString() == "准备演示材料");

        var other = await partner.GetAsync("/api/v1/search?q=" + Uri.EscapeDataString("演示"));
        var otherJson = await Json(other);
        Assert.Equal(0, otherJson.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task 搜索快捷词明天返回upcoming()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var json = await Json(await owner.GetAsync("/api/v1/search?q=" + Uri.EscapeDataString("明天")));
        Assert.Equal("SHORTCUT", json.GetProperty("kind").GetString());
        Assert.Equal("upcoming", json.GetProperty("targetView").GetString());
        Assert.True(json.TryGetProperty("anchorDate", out _));
    }

    [Fact]
    public async Task 日期解析返回RESOLVED且不写数据()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var res = await owner.PostAsJsonAsync("/api/v1/dates/parse",
            new { text = "两周后", refDate = "2026-12-20", timeZone = "Asia/Shanghai" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await Json(res);
        Assert.Equal("RESOLVED", json.GetProperty("status").GetString());
        Assert.Equal("2027-01-03", json.GetProperty("resolvedDate").GetString());

        var ambiguous = await Json(await owner.PostAsJsonAsync("/api/v1/dates/parse",
            new { text = "周五", refDate = "2026-12-20", timeZone = "Asia/Shanghai" }));
        Assert.Equal("AMBIGUOUS", ambiguous.GetProperty("status").GetString());
    }

    [Fact]
    public async Task 视图today返回预期字段()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var res = await owner.GetAsync("/api/v1/views/today?timeZone=Asia/Shanghai");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await Json(res);
        Assert.Equal("today", json.GetProperty("view").GetString());
        Assert.True(json.TryGetProperty("tasks", out _));
        Assert.True(json.TryGetProperty("schedules", out _));
        Assert.True(json.TryGetProperty("overdueCount", out _));
        Assert.True(json.TryGetProperty("dueSoonCount", out _));
        Assert.True(json.TryGetProperty("inboxCount", out _));
    }

    [Fact]
    public async Task 视图inbox包含种子收件箱任务()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var json = await Json(await owner.GetAsync("/api/v1/views/inbox"));
        Assert.Equal("inbox", json.GetProperty("view").GetString());
        Assert.Contains(json.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("title").GetString() == "准备演示材料");
    }

    [Fact]
    public async Task 未知视图返回404_非法时区返回422()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/views/nope")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.GetAsync("/api/v1/views/today?timeZone=Bad/Zone")).StatusCode);
    }
}
