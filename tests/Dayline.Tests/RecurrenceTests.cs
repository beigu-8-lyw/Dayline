using Dayline.Api.Common;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

public sealed partial class TaskTests
{
    [Theory]
    [InlineData("YEARLY", "2024-02-29", "2027-02-28", "2028-02-29")]
    [InlineData("MONTHLY", "2026-01-31", "2026-02-28", "2026-03-31")]
    [InlineData("WEEKLY", "2026-01-31", "2026-02-01", "2026-02-07")]
    [InlineData("DAILY", "2026-01-31", "2026-02-01", "2026-02-02")]
    public void AnchoredCycles(string frequency, string start, string after, string expected)
    {
        var r = new RecurrenceRule { StartDate = DateOnly.Parse(start), Frequency = frequency, IntervalCount = 1 };
        Assert.Equal(DateOnly.Parse(expected), CycleCalculator.Next(r, DateOnly.Parse(after)));
        r.EndDate = DateOnly.Parse(after);
        Assert.Null(CycleCalculator.Next(r, DateOnly.Parse(after)));
    }

    [Fact]
    public async Task CompletionAndScanUseOneCycleEvenAfterDeletion()
    {
        var id = await Create();
        var actor = new ActorContext { UserId = A };
        var first = new DateOnly(2026, 1, 31);
        var target = first.AddMonths(1);
        await Check(service.Checklist(A, id, new([new(null, "reset", true)]), "1"));
        await Check(service.Recurrence(actor, id, new("MONTHLY", 0, first, null), null), 422);
        await Check(service.Recurrence(actor, id, new("MONTHLY", 1, first, null), null), 201);
        var rule = fixture.Db.Rules.Single();
        var response = await Check(service.Complete(A, id, new(true)));
        var next = response.Json.GetProperty("nextInstanceId").GetGuid();
        Assert.Equal(next, await service.EnsureCycle(A, rule.Id, target));
        Assert.Equal(new DateOnly(2026, 3, 31), rule.NextCycleDate);
        var copy = fixture.Db.Tasks.Include(t => t.Checklist).Single(x => x.Id == next);
        Assert.False(copy.Checklist.Single().IsChecked);
        Assert.Null(copy.CompletedAt);
        await Check(service.Delete(A, next, "1"), 204);
        await Check(service.Complete(A, id, new(false)));
        await Check(service.Complete(A, id, new(true)));
        Assert.Single(fixture.Db.Tasks);
        Assert.Equal(2, fixture.Db.Tasks.IgnoreQueryFilters().Count());
        await Check(service.Recurrence(actor, id, new("MONTHLY", 1, first, null, false), "1"), 412);
        await Check(service.Recurrence(actor, id, new("MONTHLY", 1, first, null, false), rule.Version.ToString()));
        Assert.Null(await service.EnsureCycle(A, rule.Id, first.AddMonths(2)));
        Assert.False(rule.Active);
    }
}
