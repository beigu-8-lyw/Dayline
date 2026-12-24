using Dayline.Api;
using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

public sealed class LocalDbFactAttribute : FactAttribute
{
    public LocalDbFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("DAYLINE_TEST_LOCALDB") != "1")
            Skip = "Requires SQL Server LocalDB (enabled by Windows CI)";
    }
}

public class SqlCycleTests
{
    [LocalDbFact]
    public async Task ConcurrentScanAndCompletionGenerateOneInstance()
    {
        var database = "DaylineTests_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<DaylineDbContext>()
            .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        await using var setup = new DaylineDbContext(options);
        try
        {
            await setup.Database.MigrateAsync();
            var owner = Guid.NewGuid();
            var task = new TaskItem { OwnerId = owner, Title = "SQL", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            setup.Tasks.Add(task);
            await setup.SaveChangesAsync();
            var date = new DateOnly(2026, 1, 1);
            var service = new TaskService(setup, TimeProvider.System);
            var result = await service.Recurrence(new ActorContext { UserId = owner }, task.Id,
                new("DAILY", 1, date, null), null);
            Assert.Equal(201, (await ResultProbe.ExecuteAsync(result)).Status);
            var ruleId = task.RuleId!.Value;
            async Task Race(bool scan)
            {
                await using var db = new DaylineDbContext(options);
                var svc = new TaskService(db, TimeProvider.System);
                var outcome = await TaskRoutes.Write(db, owner, async () =>
                {
                    if (!scan) return await svc.Complete(owner, task.Id, new(true));
                    await svc.EnsureCycle(owner, ruleId, date.AddDays(1));
                    await db.SaveChangesAsync();
                    return Results.Ok();
                }, default);
                Assert.Equal(200, (await ResultProbe.ExecuteAsync((IResult)outcome!)).Status);
            }
            await Task.WhenAll(Race(true), Race(false));
            setup.ChangeTracker.Clear();
            Assert.Equal(2, await setup.Tasks.CountAsync());
            Assert.NotNull((await setup.Tasks.SingleAsync(x => x.Id == task.Id)).CompletedAt);
            Assert.Equal(date.AddDays(2), (await setup.Rules.SingleAsync()).NextCycleDate);
        }
        finally
        {
            await setup.Database.EnsureDeletedAsync();
        }
    }
}
