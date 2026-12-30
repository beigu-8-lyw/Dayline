namespace Dayline.Domain.Entities;

public class Area : IVersioned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public long Version { get; set; } = 1;
}

public class PersonalProject : IVersioned
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? AreaId { get; set; }
    public string Title { get; set; } = "";
    public string? Goal { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public long Version { get; set; } = 1;
}

public class ProjectHeading : IVersioned
{
    public int SortOrder { get; set; }
    public long Version { get; set; } = 1;
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = "";
    public bool Archived { get; set; }
}

public class TaskItem : IVersioned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? HeadingId { get; set; }
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public DateOnly? PlannedDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? DueTime { get; set; }
    public bool IsAllDay { get; set; }
    public Guid? CategoryId { get; set; }
    public bool IsSomeday { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? RuleId { get; set; }
    public DateOnly? CycleDate { get; set; }
    public long Version { get; set; } = 1;
    public List<ChecklistItem> Checklist { get; set; } = new();
    public List<TaskTag> Tags { get; set; } = new();
}

public class ChecklistItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public string Content { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsChecked { get; set; }
}

public class Tag : IVersioned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public string Name { get; set; } = "";
    public long Version { get; set; } = 1;
}

public class TaskTag
{
    public Guid OwnerId { get; set; }
    public Guid TaskId { get; set; }
    public Guid TagId { get; set; }
}

public class ProjectTag
{
    public Guid OwnerId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid TagId { get; set; }
}

public class RecurrenceRule : IVersioned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid SourceTaskId { get; set; }
    public string TimeZone { get; set; } = "Asia/Shanghai";
    public string Frequency { get; set; } = "";
    public int IntervalCount { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? NextCycleDate { get; set; }
    public bool Active { get; set; }
    public long Version { get; set; } = 1;
}
