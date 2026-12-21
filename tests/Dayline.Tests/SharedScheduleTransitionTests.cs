using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Domain.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>共享日程状态转换与幂等（设计 §9.4；AT-UC36、AT-UC37、AT-UC38）。</summary>
public class SharedScheduleTransitionTests
{
    private static SharedSchedule NewPublished() => new()
    {
        Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), PublisherId = Guid.NewGuid(),
        Title = "日程", StartAt = DateTime.UtcNow.AddHours(1), EndAt = DateTime.UtcNow.AddHours(2),
        Scope = ScheduleScope.ALL_MEMBERS, Status = SharedScheduleStatus.PUBLISHED, Version = 1
    };

    [Fact]
    public void 已发布日程可以完成并记录完成时间()
    {
        var s = NewPublished();
        var now = DateTime.UtcNow;
        Assert.True(SharedScheduleTransitions.TryComplete(s, now, out _));
        Assert.Equal(SharedScheduleStatus.COMPLETED, s.Status);
        Assert.Equal(now, s.CompletedAt);
    }

    [Fact]
    public void 重复完成幂等且保留首次完成时间()
    {
        var s = NewPublished();
        var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        SharedScheduleTransitions.TryComplete(s, first, out _);
        SharedScheduleTransitions.TryComplete(s, first.AddHours(3), out _);
        Assert.Equal(first, s.CompletedAt);
    }

    [Fact]
    public void 已取消日程不能完成()
    {
        var s = NewPublished();
        SharedScheduleTransitions.TryCancel(s, DateTime.UtcNow, out _);
        Assert.False(SharedScheduleTransitions.TryComplete(s, DateTime.UtcNow, out var err));
        Assert.NotNull(err);
    }

    [Fact]
    public void 取消后状态为已取消并退出有效列表()
    {
        var s = NewPublished();
        Assert.True(SharedScheduleTransitions.TryCancel(s, DateTime.UtcNow, out _));
        Assert.Equal(SharedScheduleStatus.CANCELLED, s.Status);
        Assert.False(s.IsActiveListVisible);
    }

    [Fact]
    public void 已完成或已取消的日程不可再修改()
    {
        var s = NewPublished();
        SharedScheduleTransitions.TryComplete(s, DateTime.UtcNow, out _);
        Assert.False(SharedScheduleTransitions.CanEdit(s, out _));
    }

    [Fact]
    public void 时间范围校验要求结束晚于开始()
    {
        var now = DateTime.UtcNow;
        Assert.False(ScheduleRules.IsValidRange(now, now));
        Assert.False(ScheduleRules.IsValidRange(now.AddHours(1), now));
        Assert.True(ScheduleRules.IsValidRange(now, now.AddHours(1)));
    }

    [Fact]
    public void 提醒时间须晚于现在且不晚于开始()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var start = now.AddHours(2);
        Assert.True(ScheduleRules.IsValidReminderTime(now.AddMinutes(30), now, start));
        Assert.False(ScheduleRules.IsValidReminderTime(now, now, start));
        Assert.False(ScheduleRules.IsValidReminderTime(start.AddMinutes(1), now, start));
    }
}
