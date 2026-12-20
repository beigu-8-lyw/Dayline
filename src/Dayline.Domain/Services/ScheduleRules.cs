namespace Dayline.Domain.Services;

/// <summary>跨午夜相交与日期范围相关校验（BR07）。</summary>
public static class ScheduleRules
{
    /// <summary>结束必须晚于开始（起止相同也不合法）。</summary>
    public static bool IsValidRange(DateTime startUtc, DateTime endUtc) => endUtc > startUtc;

    /// <summary>提醒必须晚于现在且不晚于日程开始。</summary>
    public static bool IsValidReminderTime(DateTime remindAtUtc, DateTime nowUtc, DateTime scheduleStartUtc)
        => remindAtUtc > nowUtc && remindAtUtc <= scheduleStartUtc;
}
