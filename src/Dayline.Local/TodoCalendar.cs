using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Dayline.Local;

// Task is the personal list. Keep a same-ID timed projection for the legacy
// schedule API and reminder foreign keys, in the same SaveChanges transaction.
internal sealed class TodoCalendar(Func<string> timeZone) : SaveChangesInterceptor
{
    public static void Prepare(DaylineDbContext db, string zoneId)
    {
        db.Database.EnsureCreated();
        using var transaction = db.Database.BeginTransaction();
        var columns = db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Task')").ToHashSet();
        if (!columns.Contains("StartTime")) db.Database.ExecuteSqlRaw("ALTER TABLE Task ADD COLUMN StartTime TEXT");
        if (!columns.Contains("DueTime")) db.Database.ExecuteSqlRaw("ALTER TABLE Task ADD COLUMN DueTime TEXT");
        if (!columns.Contains("IsAllDay")) db.Database.ExecuteSqlRaw("ALTER TABLE Task ADD COLUMN IsAllDay INTEGER NOT NULL DEFAULT 0");
        if (!columns.Contains("CategoryId")) db.Database.ExecuteSqlRaw("ALTER TABLE Task ADD COLUMN CategoryId TEXT");

        var zone = LocalDateRangeResolver.ResolveTimeZone(zoneId);
        foreach (var s in db.PersonalSchedules.Where(s => !db.Tasks.IgnoreQueryFilters().Any(t => t.Id == s.Id)).ToList())
            db.Tasks.Add(Import(s, zone, null));
        db.SaveChanges();
        transaction.Commit();
    }

    private static TaskItem Import(PersonalSchedule s, TimeZoneInfo zone, TaskItem? task)
    {
        var t = task ?? new TaskItem { Id = s.Id, OwnerId = s.OwnerId, CreatedAt = s.CreatedAt, Version = s.Version };
        DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        var start = Local(s.StartAt);
        var end = Local(s.EndAt);
        t.Title = s.Title;
        t.Note = s.Description;
        t.CategoryId = s.CategoryId;
        t.PlannedDate = DateOnly.FromDateTime(start);
        t.DueDate = DateOnly.FromDateTime(end);
        t.StartTime = new TimeOnly(start.Hour, start.Minute);
        t.DueTime = new TimeOnly(end.Hour, end.Minute);
        t.UpdatedAt = s.UpdatedAt;
        t.CompletedAt = s.CompletedAt;
        return t;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        var db = (DaylineDbContext)data.Context!;
        var zone = LocalDateRangeResolver.ResolveTimeZone(timeZone());
        var changes = db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToArray();
        foreach (var entry in changes)
        {
            if (entry.Entity is PersonalSchedule s)
            {
                var task = await db.Tasks.SingleOrDefaultAsync(x => x.Id == s.Id && x.OwnerId == s.OwnerId, ct);
                if (entry.State == EntityState.Deleted)
                {
                    if (task != null) task.DeletedAt = DateTime.UtcNow;
                }
                else if (task == null) db.Tasks.Add(Import(s, zone, null));
                else
                {
                    Import(s, zone, task);
                    task.Version++;
                }
            }
            if (entry.Entity is TaskItem t)
            {
                var row = await db.PersonalSchedules.SingleOrDefaultAsync(x => x.Id == t.Id && x.OwnerId == t.OwnerId, ct);
                if (entry.State == EntityState.Deleted || t.DeletedAt != null || t.IsAllDay ||
                    t.PlannedDate is not DateOnly start || t.StartTime is not TimeOnly from ||
                    t.DueDate is not DateOnly end || t.DueTime is not TimeOnly until)
                {
                    if (row != null) db.PersonalSchedules.Remove(row);
                    continue;
                }
                if (row == null)
                {
                    row = new PersonalSchedule { Id = t.Id, OwnerId = t.OwnerId, CreatedAt = t.CreatedAt };
                    db.PersonalSchedules.Add(row);
                }
                else row.Version++;
                row.Title = t.Title;
                row.Description = t.Note;
                row.CategoryId = t.CategoryId;
                row.CompletedAt = t.CompletedAt;
                row.UpdatedAt = t.UpdatedAt;
                row.StartAt = TimeZoneInfo.ConvertTimeToUtc(start.ToDateTime(from), zone);
                row.EndAt = TimeZoneInfo.ConvertTimeToUtc(end.ToDateTime(until), zone);
            }
            if (entry.Entity is ScheduleCategory category && entry.State == EntityState.Deleted)
                foreach (var todo in await db.Tasks.Where(x => x.CategoryId == category.Id).ToListAsync(ct))
                    todo.CategoryId = null;
        }
        return result;
    }
}
