namespace Dayline.Domain.Services;

/// <summary>
/// 把用户本地自然日 D 换算为 UTC 半开区间 [dayStartUtc, nextDayStartUtc)（设计 §6.3）。
/// 跨午夜日程用 startAt &lt; nextDayStartUtc AND endAt &gt; dayStartUtc 判定相交。
/// 使用 .NET TimeZoneInfo 支持跨平台 IANA 标识（如 Asia/Shanghai、America/New_York）。
/// </summary>
public static class LocalDateRangeResolver
{
    /// <summary>解析 IANA 时区；无法识别时抛出 ArgumentException。</summary>
    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new ArgumentException("timeZone 不能为空。", nameof(timeZoneId));
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException($"无法识别时区：{timeZoneId}", nameof(timeZoneId));
        }
    }

    /// <summary>把本地自然日 D 的零点换算为 UTC 时刻。</summary>
    public static DateTime DayStartUtc(DateOnly localDate, TimeZoneInfo tz)
    {
        var local = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var offset = tz.GetUtcOffset(local);
        var utc = DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
        return utc;
    }

    /// <summary>本地自然日 D 的 UTC 半开区间 [start, nextStart)。</summary>
    public static (DateTime StartUtc, DateTime NextStartUtc) RangeUtc(DateOnly localDate, TimeZoneInfo tz)
        => (DayStartUtc(localDate, tz), DayStartUtc(localDate.AddDays(1), tz));

    /// <summary>相交判定：与 [start, end) 有交集的日程满足 startAt &lt; end AND endAt &gt; start。</summary>
    public static bool Intersects(DateTime startAtUtc, DateTime endAtUtc, DateTime dayStartUtc, DateTime nextDayStartUtc)
        => startAtUtc < nextDayStartUtc && endAtUtc > dayStartUtc;

    /// <summary>把 UTC 时刻换算为指定时区的本地日期。</summary>
    public static DateOnly ToLocalDate(DateTime utc, TimeZoneInfo tz)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz));
}
