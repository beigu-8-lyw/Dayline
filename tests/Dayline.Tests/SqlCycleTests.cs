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
    private static readonly Lazy<bool> Available = new(Probe, LazyThreadSafetyMode.ExecutionAndPublication);

    public LocalDbFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("DAYLINE_TEST_LOCALDB") != "1")
            Skip = "Requires SQL Server LocalDB (enabled by Windows CI)";
        else if (!Available.Value)
            Skip = "SQL Server LocalDB could not be started on this runner (environment issue)";
    }

    private static readonly string[] FailureMarkers =
    {
        "Cannot create an automatic instance", "failed because of the following error",
        "无法创建自动实例", "启动失败", "启动 LocalDB 实例失败"
    };

    /// <summary>
    /// 探测 LocalDB 是否真的可用。`sqllocaldb start` 失败时退出码仍为 0
    /// （输出 Cannot create an automatic instance），所以不能只看退出码。
    /// 探测结果按进程缓存，避免每个测试重复启动。
    /// </summary>
    private static bool Probe()
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("sqllocaldb", "start MSSQLLocalDB")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                if (p is null) return false;
                var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(30_000);
                if (output.Trim().Length > 0
                    && !FailureMarkers.Any(m => output.Contains(m, StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
            catch (Exception)
            {
                // 环境里没有 sqllocaldb（非 Windows / 未安装）→ 判定不可用
                return false;
            }
            Thread.Sleep(TimeSpan.FromSeconds(3));
        }
        return false;
    }
}

public class SqlCycleTests
{
    /// <summary>
    /// LocalDB 实例偶发启动失败（error 50 / Win32 0x89c5010a "SQL Server process failed to start"）。
    /// GitHub Actions 的 `sqllocaldb start MSSQLLocalDB` 步骤本身也可能输出
    /// "Cannot create an automatic instance"（退出码仍为 0）。此时在测试内主动
    /// 调 `sqllocaldb start MSSQLLocalDB` 重启实例并重试（最多 3 次）。
    /// 若重试仍失败，让 SqlException 抛出（LocalDbFactAttribute 的探测已保证可达才会运行）。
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
            catch (SqlException ex) when (IsLocalDbStartupFailure(ex) && attempt < 3)
            {
                // 重试 3 次（每次先尝试 sqllocaldb start）。仍失败则让异常抛出：
                // LocalDbFactAttribute 的 Probe 已探测 LocalDB 可用，走到这里说明是运行中抖动。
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
