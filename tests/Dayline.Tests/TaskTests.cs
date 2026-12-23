using System.Text.Json;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

public sealed partial class TaskTests : IDisposable
{
    private readonly TestDb fixture = new();
    private readonly FakeClock clock = new(DateTimeOffset.Parse("2026-01-31T03:00:00Z"));
    private readonly TaskService service;
    private static readonly Guid A = TestDb.UserA, B = TestDb.UserB;
    public TaskTests() => service = new(fixture.Db, clock);
    public void Dispose() => fixture.Dispose();
    private static async Task<ResultProbe.Probe> Check(Task<IResult> call, int status = 200)
    {
        var p = await ResultProbe.ExecuteAsync(await call);
        Assert.Equal(status, p.Status);
        return p;
    }
    private static JsonElement Body(object value) => JsonSerializer.SerializeToElement(value);
    private async Task<Guid> Create() => (await Check(service.Save(A, null, Body(new { title = " inbox " }), null), 201))
        .Json.GetProperty("id").GetGuid();

    [Fact]
    public async Task OrganizePreservesIdentityAndProgress()
    {
        var p = new PersonalProject { Id = Guid.NewGuid(), OwnerId = A };
        var h = new ProjectHeading { Id = Guid.NewGuid(), ProjectId = p.Id };
        fixture.Db.AddRange(p, h);
        await fixture.Db.SaveChangesAsync();
        var id = await Create();
        await Check(service.Get(B, id), 404);
        await Check(service.Save(A, id, Body(new { headingId = h.Id }), "1"), 422);
        await Check(service.Save(A, id, Body(new { plannedDate = "2026-01-31", dueDate = "2026-01-30" }), "1"), 422);
        var moved = await Check(service.Save(A, id, Body(new { projectId = p.Id, headingId = h.Id }), "1"));
        Assert.Equal("\"2\"", moved.ETag);
        Assert.Equal(id, moved.Json.GetProperty("id").GetGuid());
        Assert.Empty((await Check(service.List(A, null, null, null, true))).Json.GetProperty("items").EnumerateArray());
        await Check(service.Delete(A, id, "1"), 412);
        var done = await Check(service.Complete(A, id, new(true)));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(done.Body, (await Check(service.Complete(A, id, new(true)))).Body);
        Assert.Equal(1, (await Check(service.Progress(A, p.Id))).Json.GetProperty("completed").GetInt32());
        var open = await Check(service.Complete(A, id, new(false)));
        var inbox = await Check(service.Save(A, id, Body(new { projectId = (Guid?)null }), open.ETag));
        Assert.Null(inbox.Json.GetProperty("headingId").GetString());
        await Check(service.Delete(A, id, inbox.ETag), 204);
        await Check(service.Get(A, id), 404);
        Assert.Empty(fixture.Db.Tasks);
        Assert.Single(fixture.Db.Tasks.IgnoreQueryFilters());
    }

    [Fact]
    public async Task ChecklistDoesNotCompleteTask()
    {
        var id = await Create();
        var p = await Check(service.Checklist(A, id, new([new(null, " first ", true)]), "1"));
        var key = p.Json.GetProperty("checklist")[0].GetProperty("id").GetGuid();
        await Check(service.Checklist(A, id, new([new(Guid.NewGuid(), "wrong", false)]), p.ETag), 422);
        await Check(service.Checklist(A, id, new([new(null, "second", true), new(key, "edited", true)]), p.ETag));
        fixture.Db.ChangeTracker.Clear();
        var row = (await Check(service.Get(A, id))).Json;
        Assert.Equal(key, row.GetProperty("checklist")[1].GetProperty("id").GetGuid());
        Assert.Null(row.GetProperty("completedAt").GetString());
        await Check(service.Checklist(A, id, new([]), "3"));
        Assert.Empty(fixture.Db.Set<ChecklistItem>());
    }

    [Fact]
    public async Task TagsAreOwnedAndRemovalKeepsBothParents()
    {
        var id = await Create();
        var project = new PersonalProject { Id = Guid.NewGuid(), OwnerId = A };
        fixture.Db.Add(project);
        var tag = await Check(service.ChangeTag(A, null, new("work"), null), 201);
        var key = tag.Json.GetProperty("id").GetGuid();
        await Check(service.ChangeTag(B, key, null, "1"), 404);
        var other = (await Check(service.ChangeTag(B, null, new("work"), null), 201)).Json.GetProperty("id").GetGuid();
        await Check(service.Save(A, id, Body(new { tagIds = new[] { other } }), "1"), 422);
        await Check(service.Save(A, id, Body(new { tagIds = new[] { key, key } }), "1"));
        await Check(service.ProjectTags(A, project.Id, new([key]), "1"));
        Assert.Single((await Check(service.List(A, null, null, key, null))).Json.GetProperty("items").EnumerateArray());
        await Check(service.ChangeTag(A, key, null, "1"), 204);
        Assert.Empty(fixture.Db.ProjectTags);
        Assert.Empty(fixture.Db.Set<TaskTag>());
        Assert.Single(fixture.Db.Tasks);
        Assert.Single(fixture.Db.PersonalProjects);
    }
}
