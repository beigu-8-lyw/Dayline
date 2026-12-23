using Dayline.Notifications;
using Xunit;

namespace Dayline.Tests;

/// <summary>UC46 弹出 Windows 日程通知（AT-UC46、BR22）的派发逻辑测试。</summary>
public class ReminderToastDispatcherTests
{
    private sealed class FakeClaim : IReminderClaimSource
    {
        public List<ClaimedReminder> Queue { get; } = new();
        public int Calls { get; private set; }
        public Task<IReadOnlyList<ClaimedReminder>> ClaimAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            var result = Queue.ToList();
            Queue.Clear();
            return Task.FromResult<IReadOnlyList<ClaimedReminder>>(result);
        }
    }

    private sealed class FakePresenter : IReminderNotificationPresenter
    {
        public List<ReminderNotification> Shown { get; } = new();
        public NotificationOutcome Outcome { get; set; } = NotificationOutcome.Shown;
        public bool Throw { get; set; }
        public Task<NotificationOutcome> ShowAsync(ReminderNotification notification, CancellationToken cancellationToken = default)
        {
            if (Throw) throw new InvalidOperationException("系统通知不可用");
            Shown.Add(notification);
            return Task.FromResult(Outcome);
        }
    }

    private static ClaimedReminder NewClaimed(Guid? reminderId = null, string title = "项目评审会")
        => new(reminderId ?? Guid.NewGuid(), Guid.NewGuid(), title, DateTime.UtcNow.AddHours(1));

    private static (ReminderToastDispatcher D, FakeClaim Claim, FakePresenter Presenter, InMemoryReminderNotificationStore Store, InAppBannerQueue Banners) New()
    {
        var claim = new FakeClaim();
        var presenter = new FakePresenter();
        var store = new InMemoryReminderNotificationStore();
        var banners = new InAppBannerQueue();
        var d = new ReminderToastDispatcher(claim, presenter, store, banners);
        return (d, claim, presenter, store, banners);
    }

    [Fact]
    public async Task 领取后弹出一次通知并留痕()
    {
        var (d, claim, presenter, store, _) = New();
        claim.Queue.Add(NewClaimed());
        var records = await d.PollOnceAsync();
        Assert.Single(presenter.Shown);
        Assert.Single(records);
        Assert.Equal(NotificationOutcome.Shown, records[0].Outcome);
        Assert.Single(store.Records);
    }

    [Fact]
    public async Task 同一提醒再次领取不再弹窗()
    {
        var (d, claim, presenter, _, _) = New();
        var item = NewClaimed();
        claim.Queue.Add(item);
        await d.PollOnceAsync();
        claim.Queue.Add(item); // 服务端再次返回同一 reminderId
        var records = await d.PollOnceAsync();
        Assert.Single(presenter.Shown);       // 只弹一次
        Assert.Empty(records);               // 第二次没有新记录
    }

    [Fact]
    public async Task 重启后同一提醒仍不重复弹()
    {
        var store = new InMemoryReminderNotificationStore();
        var item = NewClaimed();
        var claim1 = new FakeClaim(); claim1.Queue.Add(item);
        var p1 = new FakePresenter();
        var d1 = new ReminderToastDispatcher(claim1, p1, store, new InAppBannerQueue());
        await d1.PollOnceAsync();

        // 模拟重启：新 dispatcher、新 presenter，但沿用同一 store
        var claim2 = new FakeClaim(); claim2.Queue.Add(item);
        var p2 = new FakePresenter();
        var d2 = new ReminderToastDispatcher(claim2, p2, store, new InAppBannerQueue());
        await d2.PollOnceAsync();
        Assert.Empty(p2.Shown);
    }

    [Fact]
    public async Task 系统通知不可用时降级为应用内提示条并留痕()
    {
        var (d, claim, presenter, store, banners) = New();
        presenter.Outcome = NotificationOutcome.DegradedToInApp;
        claim.Queue.Add(NewClaimed());
        var records = await d.PollOnceAsync();
        Assert.Equal(NotificationOutcome.DegradedToInApp, records[0].Outcome);
        Assert.Single(banners.Items);
        Assert.Single(store.Records);
        Assert.Equal(NotificationOutcome.DegradedToInApp, store.Records[0].Outcome);
    }

    [Fact]
    public async Task 系统通知抛异常时同样降级而不崩溃()
    {
        var (d, claim, presenter, _, banners) = New();
        presenter.Throw = true;
        claim.Queue.Add(NewClaimed());
        var records = await d.PollOnceAsync();
        Assert.Single(records);
        Assert.Equal(NotificationOutcome.DegradedToInApp, records[0].Outcome);
        Assert.Single(banners.Items);
    }

    [Fact]
    public async Task 降级后再次领取不会重复补弹()
    {
        var (d, claim, presenter, _, banners) = New();
        presenter.Outcome = NotificationOutcome.DegradedToInApp;
        var item = NewClaimed();
        claim.Queue.Add(item);
        await d.PollOnceAsync();
        claim.Queue.Add(item);
        await d.PollOnceAsync();
        Assert.Single(banners.Items);
    }

    [Fact]
    public async Task 点击通知触发激活并携带日程id()
    {
        var (d, claim, _, _, _) = New();
        var item = NewClaimed();
        claim.Queue.Add(item);
        await d.PollOnceAsync();

        Guid? activated = null;
        d.NotificationActivated += (_, sid) => activated = sid;
        d.Activate(item.ScheduleId);
        Assert.Equal(item.ScheduleId, activated);
    }

    [Fact]
    public async Task 通知不自动完成日程()
    {
        // 用真实的 DemoHost 验证：领取并派发后，日程仍为未完成
        await using var host = new Dayline.Demo.DemoHost();
        await host.Start();
        using var http = host.Client(host.Owner);

        var before = await http.GetStringAsync($"/api/v1/personal-schedules/{host.ReminderScheduleId}");
        Assert.Contains("\"completedAt\":null", before);

        var claim = new HttpReminderClaimSource(http);
        var presenter = new FakePresenter();
        var store = new InMemoryReminderNotificationStore();
        var d = new ReminderToastDispatcher(claim, presenter, store, new InAppBannerQueue());
        var records = await d.PollOnceAsync();
        Assert.Single(records);
        Assert.Single(presenter.Shown);

        var after = await http.GetStringAsync($"/api/v1/personal-schedules/{host.ReminderScheduleId}");
        Assert.Contains("\"completedAt\":null", after);
    }

    [Fact]
    public async Task 轮询可被取消()
    {
        var (d, claim, _, _, _) = New();
        var polling = new ReminderPollingService(d, TimeSpan.FromMilliseconds(10));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await polling.RunAsync(cts.Token); // 取消后应正常返回
        Assert.True(claim.Calls >= 1);
    }

    [Fact]
    public void 文件存储持久化已通知标识()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dayline-notify-{Guid.NewGuid():N}.json");
        try
        {
            var store = new FileReminderNotificationStore(path);
            var id = Guid.NewGuid();
            Assert.False(store.HasNotified(id));
            store.MarkNotified(id);
            store.Record(new NotificationRecord(id, Guid.NewGuid(), "t", NotificationOutcome.Shown, DateTime.UtcNow));

            var reopened = new FileReminderNotificationStore(path);
            Assert.True(reopened.HasNotified(id));
            Assert.Single(reopened.Records);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
