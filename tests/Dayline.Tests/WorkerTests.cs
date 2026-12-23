using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Dayline.Tests;

public sealed class WorkerTests
{
    [Fact]
    public async Task CatchUpIncludesLocalTodayAndSkipsDisabledPeriod()
    {
        var services = new ServiceCollection();
        var clock = new FakeClock(DateTimeOffset.Parse("2026-01-03T16:05:00Z"));
        var name = Guid.NewGuid().ToString();
        services.AddSingleton<TimeProvider>(clock);
        services.AddDbContext<DaylineDbContext>(o => o.UseInMemoryDatabase(name));
        services.AddScoped<TaskService>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
        var svc = scope.ServiceProvider.GetRequiredService<TaskService>();
        var worker = new RecurrenceWorker(provider.GetRequiredService<IServiceScopeFactory>(), clock,
            NullLogger<RecurrenceWorker>.Instance);
        var actor = new ActorContext { UserId = Guid.NewGuid() };
        var start = new DateOnly(2026, 1, 1);
        var source = new TaskItem { OwnerId = actor.UserId, Title = "Review", PlannedDate = start, DueDate = start.AddDays(2) };
        db.Tasks.Add(source);
        await db.SaveChangesAsync();
        var input = new RuleInput("DAILY", 1, start, start.AddDays(7));
        await svc.Recurrence(actor, source.Id, input, null);
        await worker.Scan(default);
        await worker.Scan(default);
        db.ChangeTracker.Clear();
        Assert.Equal(4, await db.Tasks.CountAsync());
        Assert.Equal(start.AddDays(5), (await db.Tasks.SingleAsync(x => x.CycleDate == start.AddDays(3))).DueDate);
        var rule = await db.Rules.SingleAsync();
        await svc.Recurrence(actor, source.Id, input with { Active = false }, rule.Version.ToString());
        clock.Advance(TimeSpan.FromDays(3));
        await worker.Scan(default);
        Assert.Equal(4, await db.Tasks.CountAsync());
        await svc.Recurrence(actor, source.Id, input, rule.Version.ToString());
        await worker.Scan(default);
        Assert.Equal(5, await db.Tasks.CountAsync());
        Assert.True(await db.Tasks.AnyAsync(t => t.CycleDate == start.AddDays(6)));
        Assert.False(await db.Tasks.AnyAsync(t => t.CycleDate == start.AddDays(5)));
    }
}
