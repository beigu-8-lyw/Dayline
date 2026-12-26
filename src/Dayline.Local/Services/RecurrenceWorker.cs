using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed class RecurrenceWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<RecurrenceWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try { await Scan(ct).ConfigureAwait(false); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "重复任务扫描失败，下次轮询重试");
            }
        } while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false));
    }

    public async Task Scan(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<TaskService>();
        var utc = clock.GetUtcNow().UtcDateTime;
        var latest = DateOnly.FromDateTime(utc).AddDays(1);
        var candidates = await db.Rules.AsNoTracking().Where(r => r.Active && r.NextCycleDate <= latest)
            .Select(r => new { r.Id, r.OwnerId, r.TimeZone, r.NextCycleDate }).ToListAsync(ct);
        foreach (var r in candidates)
        {
            try
            {
                var today = LocalDateRangeResolver.ToLocalDate(utc, LocalDateRangeResolver.ResolveTimeZone(r.TimeZone));
                var date = r.NextCycleDate;
                for (int count = 0; count < 100 && date <= today; count++)
                {
                    var target = date!.Value;
                    db.ChangeTracker.Clear();
                    var result = await TaskRoutes.Write(db, r.OwnerId, async () =>
                    {
                        await service.EnsureCycle(r.OwnerId, r.Id, target);
                        await db.SaveChangesAsync(ct);
                        return db.Rules.Local.SingleOrDefault(x => x.Id == r.Id && x.Active)?.NextCycleDate;
                    }, ct);
                    if (result is not DateOnly next || next <= target) break;
                    date = next;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "规则 {RuleId} 生成失败", r.Id);
            }
        }
    }
}
