using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Infrastructure;

/// <summary>
/// Dayline 账号、个人项目与日程的 EF Core 上下文。
/// 表名与字段名按《Dayline-Database-Dictionary-v1.1》命名；
/// 约束（CHECK、UQ、索引）在 OnModelCreating 中声明。
/// </summary>
public partial class DaylineDbContext : DbContext
{
    public DaylineDbContext(DbContextOptions<DaylineDbContext> options) : base(options) { }

    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<AuthIdentity> AuthIdentities => Set<AuthIdentity>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<PersonalSchedule> PersonalSchedules => Set<PersonalSchedule>();
    public DbSet<ScheduleCategory> ScheduleCategories => Set<ScheduleCategory>();
    public DbSet<ScheduleReminder> ScheduleReminders => Set<ScheduleReminder>();
    public DbSet<SharedSchedule> SharedSchedules => Set<SharedSchedule>();
    public DbSet<ScheduleRecipient> ScheduleRecipients => Set<ScheduleRecipient>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<SharedProject> SharedProjects => Set<SharedProject>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<RequestReceipt> RequestReceipts => Set<RequestReceipt>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            b.Ignore<AppUser>();
            b.Ignore<AuthIdentity>();
            b.Ignore<UserSession>();
            b.Ignore<SharedProject>();
            b.Ignore<SharedSchedule>();
            b.Ignore<Membership>();
            b.Ignore<Invitation>();
            b.Ignore<ScheduleRecipient>();
            b.Ignore<RequestReceipt>();
            ConfigurePersonal(b);
            return;
        }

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

        b.Entity<AppUser>().Property(x => x.Id).HasDefaultValueSql("NEWID()");
        if (Database.IsSqlServer())
            b.Entity<AppUser>().Property(x => x.Version).HasConversion<byte[]>().IsRowVersion();

        ConfigurePersonal(b);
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
            // 每个共享项目至多且恰有一名发起者（设计 §8.3）：按 role='INITIATOR' 过滤的唯一索引
            e.HasIndex(x => x.ProjectId).IsUnique().HasDatabaseName("UQ_Membership_Initiator")
                .HasFilter("[Role] = 'INITIATOR'");
            e.HasOne<SharedProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Invitation (16) ----------
        b.Entity<Invitation>(e =>
        {
            e.ToTable("Invitation");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
            e.Property(x => x.Version);
            // 同一 (projectId, inviteeId) 仅允许一条 PENDING 邀请
            e.HasIndex(x => new { x.ProjectId, x.InviteeId }).IsUnique()
                .HasDatabaseName("UQ_Invitation_Pending").HasFilter("[Status] = 'PENDING'");
            e.HasIndex(x => new { x.InviteeId, x.Status });
            e.HasOne<SharedProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            // 邀请者须为本项目成员：复合外键 (projectId, inviterId) → Membership(projectId, userId)
            e.HasOne<Membership>().WithMany().HasForeignKey(x => new { x.ProjectId, x.InviterId })
                .HasPrincipalKey(m => new { m.ProjectId, m.UserId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.InviteeId).OnDelete(DeleteBehavior.NoAction);
            e.ToTable(t => t.HasCheckConstraint("CK_Invitation_Expiry", "[ExpiresAt] > [CreatedAt]"));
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

    private static void ConfigurePersonal(ModelBuilder b)
    {
        ConfigureTasks(b);
        foreach (var type in b.Model.GetEntityTypes().Where(t => typeof(IVersioned).IsAssignableFrom(t.ClrType)))
            b.Entity(type.ClrType).Property(nameof(IVersioned.Version)).IsConcurrencyToken();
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
                v.Version = (long)entry.Property(nameof(IVersioned.Version)).OriginalValue! + 1;
        }
    }
}
