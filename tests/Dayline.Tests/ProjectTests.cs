using System.Net;
using Dayline.Client;
using Dayline.Demo;
using Xunit;

namespace Dayline.Tests;

public class ProjectTests
{
    private static async Task Reject(HttpStatusCode status, Func<Task> action) =>
        Assert.Equal(status, (await Assert.ThrowsAsync<HttpRequestException>(action)).StatusCode);

    [Theory]
    [InlineData("complete", "COMPLETED")]
    [InlineData("archive", "ARCHIVED")]
    public async Task ProjectLifecycle(string transition, string status)
    {
        await using var host = new DemoHost();
        await host.Start();
        using var client = host.Client(host.Owner);
        using var partner = host.Client(host.Partner);
        var api = new TaskApi(client);
        var other = new TaskApi(partner);
        var area = await api.Send<AreaRow>(HttpMethod.Post, "areas", new { name = "工作", sortOrder = 2 });
        await Reject(HttpStatusCode.UnprocessableEntity, () => other.Send<object>(HttpMethod.Post,
            "projects", new { title = "外部", areaId = area.Id }));
        var p = await api.Send<ProjectRow>(HttpMethod.Post, "projects", new { title = "测试" });
        var path = $"projects/{p.Id}";
        await Reject(HttpStatusCode.NotFound, () => other.Read<ProjectDetail>(path));
        Assert.Null((await api.Read<ProjectDetail>(path)).Progress);
        var h = await api.Send<HeadingRow>(HttpMethod.Post, path + "/headings", new { title = "计划" });
        var task = await api.Send<TaskRow>(HttpMethod.Post, "tasks", new { title = "任务", projectId = p.Id, headingId = h.Id });
        await api.Send<object>(HttpMethod.Put, $"tasks/{task.Id}/completion", new { completed = true });
        var edit = new { title = "移动", goal = "发布", areaId = area.Id };
        p = await api.Send<ProjectRow>(HttpMethod.Put, path, edit, p.Version);
        await Reject(HttpStatusCode.PreconditionFailed, () => api.Send<object>(HttpMethod.Put, path, edit, p.Version - 1));
        var detail = await api.Read<ProjectDetail>(path);
        Assert.Equal(1d, detail.Progress);
        Assert.Equal(h.Id, Assert.Single(detail.Tasks).HeadingId);
        var remove = $"areas/{area.Id}/delete";
        await Reject(HttpStatusCode.Conflict, () => api.Send<object>(HttpMethod.Post, remove,
            new { action = "keep", affectedIds = Array.Empty<Guid>() }, area.Version));
        await api.Send<object>(HttpMethod.Post, remove, new { action = "keep", affectedIds = new[] { p.Id } }, area.Version);
        p = (await api.Read<ProjectDetail>(path)).Project;
        Assert.Null(p.AreaId);
        await api.Send<object>(HttpMethod.Post, path + "/" + transition, version: p.Version);
        Assert.DoesNotContain((await api.Read<Targets>("tasks/targets")).Projects, x => x.Id == p.Id);
        Assert.Contains((await api.Read<ProjectIndex>("projects")).Projects, x => x.Id == p.Id && x.Status == status);
        Assert.Single((await api.Read<ProjectDetail>(path)).Tasks);
        await Reject(HttpStatusCode.Conflict, () => api.Send<object>(HttpMethod.Put,
            $"tasks/{task.Id}/completion", new { completed = false }));
        await Reject(HttpStatusCode.Conflict, () => api.Send<object>(HttpMethod.Patch,
            $"tasks/{task.Id}", new { projectId = (Guid?)null }, 2));
        await Reject(HttpStatusCode.Conflict, () => api.Send<object>(HttpMethod.Post, path + "/headings", new { title = "新" }));
    }

    [Theory]
    [InlineData("keep")]
    [InlineData("delete")]
    public async Task DeleteOnlyConfirmedTasks(string action)
    {
        await using var host = new DemoHost();
        await host.Start();
        using var client = host.Client(host.Owner);
        var api = new TaskApi(client);
        var path = $"projects/{host.Project}";
        var h = Assert.Single((await api.Read<ProjectDetail>(path)).Headings);
        var url = $"{path}/headings/{h.Id}";
        h = await api.Send<HeadingRow>(HttpMethod.Put, url, new { title = "准备", sortOrder = 3 }, h.Version);
        var item = new { title = "测试", projectId = host.Project, headingId = h.Id };
        var task = await api.Send<TaskRow>(HttpMethod.Post, "tasks", item);
        var extra = await api.Send<TaskRow>(HttpMethod.Post, "tasks", item);
        var scope = new { action, affectedIds = new[] { task.Id } };
        await Reject(HttpStatusCode.Conflict, () => api.Send<object>(HttpMethod.Post, url + "/delete", scope, h.Version));
        await api.Send<object>(HttpMethod.Delete, $"tasks/{extra.Id}", version: extra.Version);
        await api.Send<object>(HttpMethod.Post, url + "/delete", scope, h.Version);
        var result = await api.Read<ProjectDetail>(path);
        Assert.Empty(result.Headings);
        if (action == "keep") Assert.Null(Assert.Single(result.Tasks).HeadingId);
        else Assert.Empty(result.Tasks);
    }
    [Fact]
    public async Task OrderedAreasAndArchivedHeadingsRespectTaskOwnership()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var client = host.Client(host.Owner);
        var api = new TaskApi(client);
        await Reject(HttpStatusCode.UnprocessableEntity, () => api.Send<object>(HttpMethod.Post, "areas", new { name = " " }));
        var area = await api.Send<AreaRow>(HttpMethod.Post, "areas", new { name = "A", sortOrder = 1 });
        await api.Send<AreaRow>(HttpMethod.Post, "areas", new { name = "B", sortOrder = 2 });
        await api.Send<object>(HttpMethod.Put, $"areas/{area.Id}", new { name = "C", sortOrder = 3 }, area.Version);
        Assert.Equal(new[] { "B", "C" }, (await api.Read<ProjectIndex>("projects")).Areas.Select(a => a.Name));
        var path = $"projects/{host.Project}";
        var h = Assert.Single((await api.Read<ProjectDetail>(path)).Headings);
        var input = new { title = "计划", projectId = host.Project, headingId = h.Id };
        var t = await api.Send<TaskRow>(HttpMethod.Post, "tasks", input);
        var other = (await api.Read<ProjectIndex>("projects")).Projects.Single(x => x.Id != host.Project);
        await Reject(HttpStatusCode.UnprocessableEntity, () => api.Send<object>(HttpMethod.Post, "tasks",
            new { title = "无效分组", projectId = other.Id, headingId = h.Id }));
        await api.Send<object>(HttpMethod.Post, path + "/headings", new { title = "第一组", sortOrder = 1 });
        await api.Send<object>(HttpMethod.Put, $"{path}/headings/{h.Id}",
            new { title = "旧计划", sortOrder = 2, archived = true }, h.Version);
        Assert.Equal(h.Id, (await api.Read<ProjectDetail>(path)).Headings.Last().Id);
        Assert.DoesNotContain((await api.Read<Targets>("tasks/targets")).Headings, x => x.Id == h.Id);
        await Reject(HttpStatusCode.UnprocessableEntity, () => api.Send<object>(HttpMethod.Post, "tasks", input));
        var updated = await api.Send<TaskRow>(HttpMethod.Patch, $"tasks/{t.Id}", new { title = "更新" }, t.Version);
        Assert.Equal(h.Id, updated.HeadingId);
        var recurrence = $"tasks/{t.Id}/recurrence";
        await api.Send<object>(HttpMethod.Put, recurrence, new { frequency = "DAILY", intervalCount = 1,
            startDate = DateOnly.FromDateTime(DateTime.Today) });
        await api.Send<object>(HttpMethod.Put, $"tasks/{t.Id}/completion", new { completed = true });
        var detail = await api.Read<ProjectDetail>(path);
        Assert.Equal(.5, detail.Progress);
        Assert.Null(detail.Tasks.Single(x => x.Id != t.Id).HeadingId);
        await api.Send<object>(HttpMethod.Post, path + "/archive", version: detail.Project.Version);
        Assert.False((await api.Read<RuleResponse>(recurrence)).Rule!.Active);
    }
}
