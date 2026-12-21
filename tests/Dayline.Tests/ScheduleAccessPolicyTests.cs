using Dayline.Domain.Entities;
using Dayline.Domain.Enums;
using Dayline.Domain.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>共享日程统一可见性谓词（设计 §9.3；AT-UC34、AT-UC39、AT-NFR01-03）。</summary>
public class ScheduleAccessPolicyTests
{
    private static SharedSchedule Sched(ScheduleScope scope, Guid publisher) => new()
    {
        Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), PublisherId = publisher,
        Scope = scope, Status = SharedScheduleStatus.PUBLISHED
    };

    [Fact]
    public void 全体成员日程对所有有效成员可见()
    {
        var s = Sched(ScheduleScope.ALL_MEMBERS, Guid.NewGuid());
        Assert.True(ScheduleAccessPolicy.VisibleTo(s, Guid.NewGuid(), true, new HashSet<Guid>()));
    }

    [Fact]
    public void 非成员看不到全体日程()
    {
        var s = Sched(ScheduleScope.ALL_MEMBERS, Guid.NewGuid());
        Assert.False(ScheduleAccessPolicy.VisibleTo(s, Guid.NewGuid(), false, new HashSet<Guid>()));
    }

    [Fact]
    public void 定向日程仅发布者与接收人可见_未入选的发起者也不可见()
    {
        var publisher = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var initiatorNotSelected = Guid.NewGuid();
        var s = Sched(ScheduleScope.TARGETED_MEMBERS, publisher);
        var rec = new HashSet<Guid> { recipient };

        Assert.True(ScheduleAccessPolicy.VisibleTo(s, publisher, true, rec));
        Assert.True(ScheduleAccessPolicy.VisibleTo(s, recipient, true, rec));
        Assert.False(ScheduleAccessPolicy.VisibleTo(s, initiatorNotSelected, true, rec));
    }

    [Fact]
    public void 成员资格失效后即使接收关系仍在也不可见()
    {
        var publisher = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var s = Sched(ScheduleScope.TARGETED_MEMBERS, publisher);
        Assert.False(ScheduleAccessPolicy.VisibleTo(s, recipient, isActiveMember: false, new HashSet<Guid> { recipient }));
    }

    [Fact]
    public void 取消状态由列表过滤而非可见性谓词处理()
    {
        var s = Sched(ScheduleScope.ALL_MEMBERS, Guid.NewGuid());
        s.Status = SharedScheduleStatus.CANCELLED;
        Assert.True(ScheduleAccessPolicy.VisibleTo(s, Guid.NewGuid(), true, new HashSet<Guid>()));
        Assert.False(s.IsActiveListVisible);
    }
}
