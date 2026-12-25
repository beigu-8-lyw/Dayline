using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dayline.Demo;
using Xunit;

namespace Dayline.Tests;

/// <summary>
/// 任务、个人项目、领域/分组、标签路由的 HTTP 层端到端测试
/// （UC03–UC19、UC29 的路由挂载、Bearer 认证、ETag/If-Match、状态码）。
/// 服务层行为已由 TaskTests / ProjectTests 覆盖；这里验证 HTTP 契约。
/// </summary>
public class TaskProjectHttpTests
{
    private static async Task<JsonElement> Json(HttpResponseMessage res)
        => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static string Etag(HttpResponseMessage res)
    {
        Assert.True(res.Headers.TryGetValues("ETag", out var values), "response 缺少 ETag 標頭");
        return values.Single();
    }

    private static HttpRequestMessage WithIfMatch(HttpMethod method, string path, object? body, string etag)
    {
        var req = new HttpRequestMessage(method, path);
        if (body != null) req.Content = JsonContent.Create(body);
        req.Headers.TryAddWithoutValidation("If-Match", etag);
        return req;
    }

    [Fact]
    public async Task 未认证访问任务与项目与标签返回401()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var anon = new HttpClient { BaseAddress = host.Client(host.Owner).BaseAddress };
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/tasks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/tags")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/v1/tasks", new { title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/v1/projects", new { title = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/v1/tags", new { name = "x" })).StatusCode);
    }

    [Fact]
    public async Task 任务建立返回201与ETag_校验_更新_完成_删除()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var other = host.Client(host.Partner);

        var created = await owner.PostAsJsonAsync("/api/v1/tasks", new { title = " HTTP 任务 ", note = "备注" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var etag = Etag(created);
        var dto = await Json(created);
        var id = dto.GetProperty("id").GetGuid();
        Assert.Equal("HTTP 任务", dto.GetProperty("title").GetString());
        Assert.Equal(1, dto.GetProperty("version").GetInt64());

        // 他人 404
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/tasks/{id}")).StatusCode);

        // 旧 If-Match → 412
        var stale = WithIfMatch(HttpMethod.Patch, $"/api/v1/tasks/{id}", new { title = "改" }, "\"0\"");
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await owner.SendAsync(stale)).StatusCode);

        // 正确 If-Match → 200，版本 +1
        var patched = await owner.SendAsync(WithIfMatch(HttpMethod.Patch, $"/api/v1/tasks/{id}",
            new { title = "改", plannedDate = "2026-12-30", dueDate = "2026-12-31" }, etag));
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);
        var patchedDto = await Json(patched);
        Assert.Equal("改", patchedDto.GetProperty("title").GetString());
        Assert.Equal(2, patchedDto.GetProperty("version").GetInt64());

        // 完成 → completedAt 非空
        var completed = await owner.PutAsJsonAsync($"/api/v1/tasks/{id}/completion", new { completed = true });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.NotEqual(JsonValueKind.Null, (await Json(completed)).GetProperty("completedAt").ValueKind);

        // 删除 → 204，之后 404
        var delete = WithIfMatch(HttpMethod.Delete, $"/api/v1/tasks/{id}", null, Etag(completed));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SendAsync(delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/tasks/{id}")).StatusCode);
    }

    [Fact]
    public async Task 任务校验失败返回422()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.PostAsJsonAsync("/api/v1/tasks", new { title = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.PostAsJsonAsync("/api/v1/tasks",
            new { title = "x", plannedDate = "2026-12-31", dueDate = "2026-12-30" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.PostAsJsonAsync("/api/v1/tasks",
            new { title = "x", tagIds = new[] { Guid.NewGuid() } })).StatusCode);
    }

    [Fact]
    public async Task 任务列表筛选_收件箱与标签()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        var tag = await owner.PostAsJsonAsync("/api/v1/tags", new { name = "課程" });
        Assert.Equal(HttpStatusCode.Created, tag.StatusCode);
        var tagId = (await Json(tag)).GetProperty("id").GetGuid();

        var created = await owner.PostAsJsonAsync("/api/v1/tasks", new { title = "帶標籤", tagIds = new[] { tagId } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Json(created)).GetProperty("id").GetGuid();

        var byTag = await Json(await owner.GetAsync($"/api/v1/tasks?tagId={tagId}"));
        Assert.Contains(byTag.GetProperty("items").EnumerateArray(), t => t.GetProperty("id").GetGuid() == id);

        var inbox = await Json(await owner.GetAsync("/api/v1/tasks?inbox=true"));
        Assert.Contains(inbox.GetProperty("items").EnumerateArray(), t => t.GetProperty("id").GetGuid() == id);

        var all = await Json(await owner.GetAsync("/api/v1/tasks"));
        Assert.Contains(all.GetProperty("items").EnumerateArray(), t => t.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task 标签建立改名删除_删除保留任务()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);

        var created = await owner.PostAsJsonAsync("/api/v1/tags", new { name = "標籤A" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var etag = Etag(created);
        var dto = await Json(created);
        var id = dto.GetProperty("id").GetGuid();

        var task = await owner.PostAsJsonAsync("/api/v1/tasks", new { title = "保留", tagIds = new[] { id } });
        var taskId = (await Json(task)).GetProperty("id").GetGuid();

        var renamed = await owner.SendAsync(WithIfMatch(HttpMethod.Patch, $"/api/v1/tags/{id}", new { name = "標籤B" }, etag));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);

        var delete = WithIfMatch(HttpMethod.Delete, $"/api/v1/tags/{id}", null, Etag(renamed));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.SendAsync(delete)).StatusCode);

        var tags = await Json(await owner.GetAsync("/api/v1/tags"));
        Assert.DoesNotContain(tags.GetProperty("items").EnumerateArray(), t => t.GetProperty("id").GetGuid() == id);
        // 删除标签保留任务
        var kept = await owner.GetAsync($"/api/v1/tasks/{taskId}");
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
    }

    [Fact]
    public async Task 项目建立_更新_分组_完成_跨账号隔离()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var other = host.Client(host.Partner);

        var created = await owner.PostAsJsonAsync("/api/v1/projects", new { title = "HTTP 項目", goal = "目標" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var etag = Etag(created);
        var dto = await Json(created);
        var id = dto.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/projects/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/projects/{id}/progress")).StatusCode);

        var renamed = await owner.SendAsync(WithIfMatch(HttpMethod.Put, $"/api/v1/projects/{id}",
            new { title = "改名", goal = "新目標" }, etag));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);

        var heading = await owner.PostAsJsonAsync($"/api/v1/projects/{id}/headings", new { title = "分組" });
        Assert.Equal(HttpStatusCode.Created, heading.StatusCode);

        var detail = await Json(await owner.GetAsync($"/api/v1/projects/{id}"));
        Assert.Equal("改名", detail.GetProperty("project").GetProperty("title").GetString());
        Assert.Contains(detail.GetProperty("headings").EnumerateArray(), h => h.GetProperty("title").GetString() == "分組");

        var complete = await owner.SendAsync(WithIfMatch(HttpMethod.Post, $"/api/v1/projects/{id}/complete", null, Etag(renamed)));
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var after = await Json(await owner.GetAsync($"/api/v1/projects/{id}"));
        Assert.Equal("COMPLETED", after.GetProperty("project").GetProperty("status").GetString());
    }

    [Fact]
    public async Task 项目跨账号修改返回404()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);
        using var other = host.Client(host.Partner);
        var detail = await owner.GetAsync($"/api/v1/projects/{host.Project}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var etag = Etag(detail);

        var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/projects/{host.Project}")
        { Content = JsonContent.Create(new { title = "偷改", goal = "x" }) };
        req.Headers.TryAddWithoutValidation("If-Match", etag);
        Assert.Equal(HttpStatusCode.NotFound, (await other.SendAsync(req)).StatusCode);
    }

    [Fact]
    public async Task 领域与分组路由存在且校验()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var owner = host.Client(host.Owner);

        var area = await owner.PostAsJsonAsync("/api/v1/areas", new { name = "領域", sortOrder = 3 });
        Assert.Equal(HttpStatusCode.Created, area.StatusCode);
        var areaDto = await Json(area);
        var areaId = areaDto.GetProperty("id").GetGuid();

        var index = await Json(await owner.GetAsync("/api/v1/projects"));
        Assert.Contains(index.GetProperty("areas").EnumerateArray(), a => a.GetProperty("id").GetGuid() == areaId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await owner.PostAsJsonAsync("/api/v1/areas", new { name = " " })).StatusCode);
    }
}
