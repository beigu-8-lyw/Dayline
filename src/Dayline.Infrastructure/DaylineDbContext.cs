using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Infrastructure;

/// <summary>
/// Dayline 账号、个人项目与日程的 EF Core 上下文。
/// 表名与字段名按《Dayline-Database-Dictionary-v1.1》命名；
/// 约束（CHECK、UQ、索引）在 OnModelCreating 中声明。
/// </summary>
public class DaylineDbContext : DbContext
{
    public DaylineDbContext(DbContextOptions<DaylineDbContext> options) : base(options) { }

    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<AuthIdentity> AuthIdentities => Set<AuthIdentity>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<PersonalProject> PersonalProjects => Set<PersonalProject>();
    public DbSet<ProjectHeading> ProjectHeadings => Set<ProjectHeading>();

    public DbSet<PersonalSchedule> PersonalSchedules => Set<PersonalSchedule>();
    public DbSet<ScheduleCategory> ScheduleCategories => Set<ScheduleCategory>();
    public DbSet<ScheduleReminder> ScheduleReminders => Set<ScheduleReminder>();
    public DbSet<SharedSchedule> SharedSchedules => Set<SharedSchedule>();
    public DbSet<ScheduleRecipient> ScheduleRecipients => Set<ScheduleRecipient>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<SharedProject> SharedProjects => Set<SharedProject>();
    public DbSet<RequestReceipt> RequestReceipts => Set<RequestReceipt>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>(e =>
        {
            e.ToTable("AppUser", t => t.HasCheckConstraint("CK_AppUser_Name", "LEN([DisplayName]) > 0"));
            e.ToTable(t => t.HasCheckConstraint("CK_AppUser_Credentials",
                "([LoginName] IS NULL AND [PasswordHash] IS NULL) OR ([LoginName] IS NOT NULL AND [PasswordHash] IS NOT NULL)"));
            e.Property(x => x.LoginName).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.HasIndex(x => x.LoginName).IsUnique().HasDatabaseName("UQ_AppUser_LoginName")
                .HasFilter("[LoginName] IS NOT NULL");
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.TimeZone).HasMaxLength(100);
            e.Property(x => x.CreatedAt).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        b.Entity<AuthIdentity>(e =>
        {
            e.ToTable("AuthIdentity");
            e.HasKey(x => new { x.Issuer, x.Subject });
            e.Property(x => x.Issuer).HasMaxLength(300).IsUnicode(false).UseCollation("Latin1_General_100_BIN2");
            e.Property(x => x.Subject).HasMaxLength(200).UseCollation("Latin1_General_100_BIN2");
            e.Property(x => x.BoundAt).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<UserSession>(e =>
        {
            e.ToTable("UserSession", t => t.HasCheckConstraint("CK_UserSession_Time",
                "[ExpiresAt] > [CreatedAt] AND ([RevokedAt] IS NULL OR [RevokedAt] >= [CreatedAt])"));
            e.Property(x => x.Id).HasDefaultValueSql("NEWID()");
            e.Property(x => x.TokenHash).HasColumnType("binary(32)");
            e.Property(x => x.DeviceName).HasMaxLength(100);
            e.Property(x => x.CreatedAt).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.ExpiresAt).HasPrecision(3);
            e.Property(x => x.RevokedAt).HasPrecision(3);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<Area>(e =>
        {
            e.ToTable("Area", t => t.HasCheckConstraint("CK_Area_Fields", "[SortOrder] >= 0 AND LEN([Name]) > 0"));
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.HasIndex(x => new { x.OwnerId, x.SortOrder, x.Id });
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<PersonalProject>(e =>
        {
            e.ToTable("PersonalProject", t =>
            {
                t.HasCheckConstraint("CK_PersonalProject_Title", "LEN([Title]) > 0");
                t.HasCheckConstraint("CK_PersonalProject_Status", """
                    ([Status] = 'ACTIVE' AND [CompletedAt] IS NULL AND [ArchivedAt] IS NULL)
                    OR ([Status] = 'COMPLETED' AND [CompletedAt] IS NOT NULL AND [ArchivedAt] IS NULL)
                    OR ([Status] = 'ARCHIVED' AND [ArchivedAt] IS NOT NULL)
                    """);
            });
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Status).HasConversion<string>().IsUnicode(false).HasMaxLength(12)
                .HasDefaultValue(PersonalProjectStatus.ACTIVE);
            e.Property(x => x.CreatedAt).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(x => x.CompletedAt).HasPrecision(3);
            e.Property(x => x.ArchivedAt).HasPrecision(3);
            e.HasAlternateKey(x => new { x.OwnerId, x.Id });
            e.HasIndex(x => new { x.OwnerId, x.Status, x.AreaId });
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Area).WithMany().HasForeignKey(x => new { x.OwnerId, x.AreaId })
                .HasPrincipalKey(x => new { x.OwnerId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<ProjectHeading>(e =>
        {
            e.ToTable("ProjectHeading", t => t.HasCheckConstraint("CK_ProjectHeading_Fields",
                "[SortOrder] >= 0 AND LEN([Title]) > 0"));
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.Property(x => x.IsArchived).HasDefaultValue(false);
            e.HasAlternateKey(x => new { x.ProjectId, x.Id });
            e.HasIndex(x => new { x.ProjectId, x.IsArchived, x.SortOrder });
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.NoAction);
        });

        foreach (var type in new[] { typeof(AppUser), typeof(Area), typeof(PersonalProject), typeof(ProjectHeading) })
        {
            b.Entity(type).Property<Guid>("Id").HasDefaultValueSql("NEWID()");
            var version = b.Entity(type).Property<long>(nameof(IVersioned.Version)).IsConcurrencyToken();
            if (Database.IsSqlServer()) version.HasConversion<byte[]>().IsRowVersion();
        }

        // ---------- PersonalSchedule (13) ----------
        b.Entity<PersonalSchedule>(e =>
        {
            e.ToTable("PersonalSchedule");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.OwnerId).IsRequired();
            e.Property(x => x.StartAt).IsRequired();
            e.Property(x => x.EndAt).IsRequired();
            e.Property(x => x.Version);
            e.HasIndex(x => new { x.OwnerId, x.StartAt });
            e.HasIndex(x => x.CategoryId);
            // 同一账号的分类校验由应用层负责（跨表 ownerId 一致性）
            e.ToTable(t => t.HasCheckConstraint("CK_PersonalSchedule_Time", "[EndAt] > [StartAt]"));
        });

        // ---------- ScheduleCategory (20) ----------
        b.Entity<ScheduleCategory>(e =>
        {
            e.ToTable("ScheduleCategory");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.Property(x => x.Color).HasMaxLength(7).HasDefaultValue("#2563EB");
            e.Property(x => x.Version);
            e.HasIndex(x => new { x.OwnerId, x.Name }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.Id }).IsUnique();
        });

        // ---------- ScheduleReminder (21) ----------
        b.Entity<ScheduleReminder>(e =>
        {
            e.ToTable("ScheduleReminder");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReminderType).HasMaxLength(16).HasDefaultValue("IN_APP");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Version);
            e.HasIndex(x => new { x.ScheduleId, x.RemindAt, x.ReminderType }).IsUnique();
            e.HasIndex(x => new { x.Status, x.RemindAt });
            e.HasOne<PersonalSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- SharedProject (14) ----------
        b.Entity<SharedProject>(e =>
        {
            e.ToTable("SharedProject");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Version);
        });

        // ---------- Membership (15) ----------
        b.Entity<Membership>(e =>
        {
            e.ToTable("Membership");
            e.HasKey(x => new { x.ProjectId, x.UserId });
            e.Property(x => x.Role).HasMaxLength(12).IsRequired();
            e.Property(x => x.Version);
            e.HasIndex(x => new { x.UserId, x.Active, x.ProjectId });
            e.HasOne<SharedProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- SharedSchedule (17) ----------
        b.Entity<SharedSchedule>(e =>
        {
            e.ToTable("SharedSchedule");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12).IsRequired();
            e.Property(x => x.Version);
            e.HasIndex(x => new { x.ProjectId, x.Id }).IsUnique();
            e.HasOne<SharedProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_SharedSchedule_Time", "[EndAt] > [StartAt]"));
        });

        // ---------- ScheduleRecipient (18) ----------
        b.Entity<ScheduleRecipient>(e =>
        {
            e.ToTable("ScheduleRecipient");
            e.HasKey(x => new { x.ScheduleId, x.UserId });
            e.Property(x => x.ProjectId).IsRequired();
            e.HasOne<SharedSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProjectId, x.UserId });
        });

        // ---------- RequestReceipt (19) ----------
        b.Entity<RequestReceipt>(e =>
        {
            e.ToTable("RequestReceipt");
            e.HasKey(x => new { x.UserId, x.Operation, x.RequestKey });
            e.Property(x => x.Operation).HasMaxLength(64).IsRequired();
            e.Property(x => x.RequestKey).HasMaxLength(128).IsRequired();
            e.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        });
    }

    /// <summary>
    /// 保存前统一处理：写入时间戳、版本自增、分类归属等跨实体约束由服务层完成。
    /// </summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BumpVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BumpVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void BumpVersions()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Modified) continue;
            // SQL Server 的 rowversion 由数据库生成，内存数据库仍需手动递增。
            if (entry.Entity is IVersioned v &&
                entry.Property(nameof(IVersioned.Version)).Metadata.ValueGenerated !=
                    Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate)
                v.Version++;
        }
    }
}
