using Dayline.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Infrastructure;

public partial class DaylineDbContext
{
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ProjectTag> ProjectTags => Set<ProjectTag>();
    public DbSet<PersonalProject> PersonalProjects => Set<PersonalProject>();
    public DbSet<ProjectHeading> ProjectHeadings => Set<ProjectHeading>();
    public DbSet<RecurrenceRule> Rules => Set<RecurrenceRule>();

    private static void ConfigureTasks(ModelBuilder b)
    {
        var projects = b.Entity<PersonalProject>().ToTable("PersonalProject", t =>
            t.HasCheckConstraint("CK_PersonalProject_Status",
                "([Status] = 'ACTIVE' AND [ClosedAt] IS NULL) OR ([Status] IN ('COMPLETED', 'ARCHIVED') AND [ClosedAt] IS NOT NULL)"));
        var areas = b.Entity<Area>().ToTable("Area");
        areas.Property(a => a.Name).HasMaxLength(200);
        projects.Property(p => p.Goal).HasMaxLength(2000);
        projects.HasOne<Area>().WithMany().HasForeignKey(p => new { p.OwnerId, p.AreaId })
            .HasPrincipalKey(a => new { a.OwnerId, a.Id }).OnDelete(DeleteBehavior.Restrict);
        projects.Property(p => p.Title).HasMaxLength(200);
        b.Entity<ProjectHeading>().ToTable("ProjectHeading").HasOne<PersonalProject>()
            .WithMany().HasForeignKey(h => h.ProjectId);
        var tasks = b.Entity<TaskItem>().ToTable("Task", t =>
        {
            t.HasCheckConstraint("CK_Task_Date", "[PlannedDate] <= [DueDate]");
            t.HasCheckConstraint("CK_Task_Heading", "[HeadingId] IS NULL OR [ProjectId] IS NOT NULL");
        });
        tasks.HasQueryFilter(t => t.DeletedAt == null);
        tasks.Property(t => t.Title).HasMaxLength(200);
        tasks.HasIndex(t => new { t.OwnerId, t.ProjectId, t.CompletedAt });
        tasks.HasIndex(t => new { t.RuleId, t.CycleDate }).IsUnique()
            .HasFilter("[RuleId] IS NOT NULL AND [CycleDate] IS NOT NULL");
        tasks.HasOne<PersonalProject>().WithMany().HasForeignKey(t => new { t.OwnerId, t.ProjectId })
            .HasPrincipalKey(p => new { p.OwnerId, p.Id }).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne<ProjectHeading>().WithMany().HasForeignKey(t => new { t.ProjectId, t.HeadingId })
            .HasPrincipalKey(h => new { h.ProjectId, h.Id }).OnDelete(DeleteBehavior.Restrict);
        tasks.HasMany(t => t.Checklist).WithOne().HasForeignKey(c => c.TaskId);
        b.Entity<ChecklistItem>().ToTable("ChecklistItem");
        var tags = b.Entity<Tag>().ToTable("Tag");
        tags.Property(t => t.Name).HasMaxLength(50);
        tags.HasIndex(t => new { t.OwnerId, t.Name }).IsUnique();
        var tt = b.Entity<TaskTag>().ToTable("TaskTag");
        tt.HasKey(x => new { x.TaskId, x.TagId });
        tt.HasOne<TaskItem>().WithMany(t => t.Tags).HasForeignKey(x => new { x.OwnerId, x.TaskId })
            .HasPrincipalKey(t => new { t.OwnerId, t.Id });
        tt.HasOne<Tag>().WithMany().HasForeignKey(x => new { x.OwnerId, x.TagId })
            .HasPrincipalKey(t => new { t.OwnerId, t.Id });
        var pt = b.Entity<ProjectTag>().ToTable("ProjectTag");
        pt.HasKey(x => new { x.ProjectId, x.TagId });
        pt.HasOne<PersonalProject>().WithMany().HasForeignKey(x => new { x.OwnerId, x.ProjectId })
            .HasPrincipalKey(p => new { p.OwnerId, p.Id });
        pt.HasOne<Tag>().WithMany().HasForeignKey(x => new { x.OwnerId, x.TagId })
            .HasPrincipalKey(t => new { t.OwnerId, t.Id });
        var rules = b.Entity<RecurrenceRule>().ToTable("RecurrenceRule");
        rules.HasIndex(r => r.SourceTaskId).IsUnique();
        rules.HasIndex(r => new { r.Active, r.NextCycleDate });
        rules.HasOne<TaskItem>().WithMany().HasForeignKey(r => new { r.OwnerId, r.SourceTaskId })
            .HasPrincipalKey(t => new { t.OwnerId, t.Id }).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne<RecurrenceRule>().WithMany().HasForeignKey(t => new { t.OwnerId, t.RuleId })
            .HasPrincipalKey(r => new { r.OwnerId, r.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
