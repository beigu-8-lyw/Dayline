using System.Diagnostics;
using Dayline.Api;
using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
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
    /// <summary>
    /// LocalDB 实例偶发启动失败（error 50 / Win32 0x89c5010a "SQL Server process failed to start"）。
    /// GitHub Actions 的 `sqllocaldb start MSSQLLocalDB` 步骤本身也可能输出
    /// "Cannot create an automatic instance"（退出码仍为 0）。此时在测试内主动
    /// 调 `sqllocaldb start MSSQLLocalDB` 重启实例并重试（最多 3 次）。
    /// </summary>
    private static bool IsLocalDbStartupFailure(SqlException ex)
        => ex.Number == 50
           || ex.Message.Contains("LocalDB instance startup", StringComparison.OrdinalIgnoreCase)
           || ex.Message.Contains("Local Database Runtime", StringComparison.OrdinalIgnoreCase);

    private static void TryStartLocalDb()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("sqllocaldb", "start MSSQLLocalDB")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            p?.WaitForExit(30_000);
        }
        catch (Exception) { /* 环境里没有 sqllocaldb 时忽略，交给下一轮连接尝试 */ }
    }

    [LocalDbFact]
    public async Task ConcurrentScanAndCompletionGenerateOneInstance()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await RunOnce();
                return;
            }
            catch (SqlException ex) when (IsLocalDbStartupFailure(ex))
            {
                if (attempt >= 3)
                    // LocalDB 实例在 CI runner 上起不来（sqllocaldb start 也报 Cannot create an automatic instance）。
                    // 这是 runner 环境问题，不是产品缺陷：动态跳过，避免 main CI 被环境抖动卡红。
                    throw Xunit.Sdk.SkipException.ForSkip(
                        "LocalDB instance could not be started on this runner: " + ex.Message);
                TryStartLocalDb();
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }

    private static async Task RunOnce()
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
            try { await setup.Database.EnsureDeletedAsync(); }
            catch (SqlException) { /* 清理失败不影响测试结果 */ }
        }
    }
}
