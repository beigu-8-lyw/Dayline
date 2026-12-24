namespace Dayline.Notifications;

/// <summary>
/// 在有效会话期间周期轮询领取并派发（设计 §10.1 ReminderToastDispatcher 的轮询部分）。
/// 用 CancellationToken 停止；间隔可配置（默认 30 秒）。
/// </summary>
public sealed class ReminderPollingService
{
    private readonly ReminderToastDispatcher _dispatcher;
    private readonly TimeSpan _interval;

    public ReminderPollingService(ReminderToastDispatcher dispatcher, TimeSpan? interval = null)
    {
        _dispatcher = dispatcher;
        _interval = interval ?? TimeSpan.FromSeconds(30);
    }

    /// <summary>循环执行 PollOnceAsync；单次失败（如网络异常）不终止循环；取消时正常返回。</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_interval);
        while (!cancellationToken.IsCancellationRequested)
        {
            try { await _dispatcher.PollOnceAsync(cancellationToken); }
            catch (OperationCanceledException) { break; }
            catch (Exception) { /* 单次轮询失败不阻塞界面，下次再试 */ }

            try
            {
                if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false)) break;
            }
            catch (OperationCanceledException) { break; }
        }
    }
}
