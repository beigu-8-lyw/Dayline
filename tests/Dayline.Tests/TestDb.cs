using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Tests;

/// <summary>测试用内存数据库上下文。</summary>
public sealed class TestDb : IDisposable
{
    public DaylineDbContext Db { get; }
    public TestDb()
    {
        var options = new DbContextOptionsBuilder<DaylineDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        Db = new DaylineDbContext(options);
        Db.Database.EnsureCreated();
    }
    public void Dispose() => Db.Dispose();

    public static readonly Guid UserA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid UserB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid UserC = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid UserD = Guid.Parse("44444444-4444-4444-4444-444444444444");

    public Guid ProjectId { get; private set; }
    public Guid ProjectId2 { get; private set; }

    public SharedProject SeedSharedProject(params Guid[] memberIds)
    {
        var p = new SharedProject { Id = Guid.NewGuid(), Title = "共享项目", CreatedAt = DateTime.UtcNow, Version = 1 };
        Db.SharedProjects.Add(p);
        foreach (var uid in memberIds)
            Db.Memberships.Add(new Membership { ProjectId = p.Id, UserId = uid, Role = "PARTICIPANT", JoinedAt = DateTime.UtcNow, Active = true, Version = 1 });
        Db.SaveChanges();
        ProjectId = p.Id;
        return p;
    }

    public SharedProject SeedSecondProject(params Guid[] memberIds)
    {
        var p = new SharedProject { Id = Guid.NewGuid(), Title = "另一共享项目", CreatedAt = DateTime.UtcNow, Version = 1 };
        Db.SharedProjects.Add(p);
        foreach (var uid in memberIds)
            Db.Memberships.Add(new Membership { ProjectId = p.Id, UserId = uid, Role = "PARTICIPANT", JoinedAt = DateTime.UtcNow, Active = true, Version = 1 });
        Db.SaveChanges();
        ProjectId2 = p.Id;
        return p;
    }
}
