using System.Net;
using System.Net.Http.Json;
using Dayline.Client;
using Dayline.Demo;
using Xunit;

namespace Dayline.Tests;

public class DemoTests
{
    [Fact]
    public async Task DesktopAndServerExchangeTasksAndSharedVersions()
    {
        await using var host = new DemoHost();
        await host.Start();
        using var http = host.Client(host.Owner);
        using var other = host.Client(host.Partner);
        var api = new TaskApi(http);
        var partner = new TaskApi(other);
        var targets = await api.Read<Targets>("tasks/targets");
        Assert.Equal(2, targets.Projects.Length);
        var task = await api.Send<TaskRow>(HttpMethod.Post, "tasks", new { title = "demo" });
        var path = $"tasks/{task.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/v1/" + path)).StatusCode);
        var moved = await api.Send<TaskRow>(HttpMethod.Patch, path, new
        {
            projectId = host.Project,
            headingId = targets.Headings.Single().Id,
            tagIds = new[] { (await api.Read<TaskPage<TagRow>>("tags")).Items.Single().Id }
        }, task.Version);
        Assert.Single(moved.Tags);
        var checklist = await api.Send<TaskRow>(HttpMethod.Put, path + "/checklist",
            new { items = new[] { new CheckRow { Content = "step", IsChecked = true } } }, moved.Version);
        Assert.True(checklist.Checklist.Single().IsChecked);
        var first = DateOnly.FromDateTime(DateTime.Today);
        await api.Send<RuleResponse>(HttpMethod.Put, path + "/recurrence", new RuleData("WEEKLY", 1, first, null, true, 0));
        await api.Send<object>(HttpMethod.Put, path + "/completion", new { completed = true });
        var page = await api.Read<TaskPage<TaskRow>>($"tasks?projectId={host.Project}");
        var next = page.Items.Single(x => x.Id != task.Id);
        Assert.False(next.Checklist.Single().IsChecked);
        Assert.Single(next.Tags);
        Assert.Equal(first.AddDays(7), next.PlannedDate);
        var shared = $"shared-schedules/{host.Schedule}";
        var saved = await api.Send<SharedRow>(HttpMethod.Patch, shared, new { title = "changed" }, 1);
        var stale = await Assert.ThrowsAsync<HttpRequestException>(() =>
            partner.Send<SharedRow>(HttpMethod.Put, shared + "/completion", version: 1));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        await partner.Send<SharedRow>(HttpMethod.Put, shared + "/completion", version: saved.Version);
        Assert.Equal("COMPLETED", (await api.Read<SharedRow>(shared)).Status);
        http.DefaultRequestHeaders.Clear();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/v1/tasks")).StatusCode);
    }
}
