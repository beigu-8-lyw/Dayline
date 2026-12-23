using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dayline.Tests;

public class AccountProjectEntityTests
{
    [Fact]
    public void AccountAndProject_RoundTripWithRelationships()
    {
        using var fixture = new TestDb();
        var db = fixture.Db;
        var user = new AppUser { DisplayName = "用户", TimeZone = "Asia/Shanghai" };
        db.AuthIdentities.Add(new AuthIdentity { Issuer = "issuer", Subject = "A", User = user });
        db.UserSessions.Add(new UserSession
        {
            User = user, TokenHash = new byte[32], CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        var area = new Area { Name = "课程", Owner = user };
        var project = new PersonalProject { Owner = user, Area = area, Title = "软件工程" };
        db.ProjectHeadings.Add(new ProjectHeading { Project = project, Title = "设计" });
        db.SaveChanges();
        db.ChangeTracker.Clear();

        Assert.Equal(user.Id, db.AuthIdentities.Find("issuer", "A")!.UserId);
        Assert.Null(db.AuthIdentities.Find("issuer", "a"));
        Assert.Equal(user.Id, db.UserSessions.Single().UserId);
        var heading = db.ProjectHeadings.Include(h => h.Project).ThenInclude(p => p.Area).Single();
        Assert.Equal(user.Id, heading.Project.Area!.OwnerId);
        Assert.Equal(PersonalProjectStatus.ACTIVE, heading.Project.Status);
        var version = heading.Version;
        heading.IsArchived = true;
        db.SaveChanges();
        Assert.Equal(version + 1, heading.Version);
    }

    [Fact]
    public void SqlServer_GeneratesAccountAndProjectConstraints()
    {
        var options = new DbContextOptionsBuilder<DaylineDbContext>()
            .UseSqlServer("Server=localhost;Database=Dayline").Options;
        using var db = new DaylineDbContext(options);
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("PRIMARY KEY ([Issuer], [Subject])", sql);
        Assert.Contains("COLLATE Latin1_General_100_BIN2", sql);
        Assert.Contains("[TokenHash] binary(32) NOT NULL", sql);
        Assert.Contains("FOREIGN KEY ([OwnerId], [AreaId]) REFERENCES [Area] ([OwnerId], [Id])", sql);
        Assert.Contains("[Version] rowversion NOT NULL", sql);
        Assert.Contains("CK_PersonalProject_Status", sql);
        Assert.Contains("CK_AppUser_Credentials", sql);
        Assert.Contains("[PasswordHash] nvarchar(512) NULL", sql);
        Assert.Contains("UNIQUE INDEX [UQ_AppUser_LoginName] ON [AppUser] ([LoginName]) WHERE [LoginName] IS NOT NULL", sql);
    }
}
