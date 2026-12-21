using Dayline.Domain.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>跨午夜相交判定与日期范围（设计 §6.3；AT-UC20）。</summary>
public class LocalDateRangeResolverTests
{
    private static readonly TimeZoneInfo Shanghai = LocalDateRangeResolver.ResolveTimeZone("Asia/Shanghai");

    [Fact]
    public void 跨午夜日程在两个自然日都能查到()
    {
        // 本地 2026-12-20 23:30 → 2026-12-21 00:30（Asia/Shanghai，UTC+8）
        var startUtc = new DateTime(2026, 12, 20, 15, 30, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 12, 20, 16, 30, 0, DateTimeKind.Utc);
        var day1 = LocalDateRangeResolver.RangeUtc(new DateOnly(2026, 12, 20), Shanghai);
        var day2 = LocalDateRangeResolver.RangeUtc(new DateOnly(2026, 12, 21), Shanghai);

        Assert.True(LocalDateRangeResolver.Intersects(startUtc, endUtc, day1.StartUtc, day1.NextStartUtc));
        Assert.True(LocalDateRangeResolver.Intersects(startUtc, endUtc, day2.StartUtc, day2.NextStartUtc));
    }

    [Fact]
    public void 结束恰为次日零点的日程不在次日出现()
    {
        // 本地 22:00 → 次日 00:00 = UTC 14:00 → 16:00
        var startUtc = new DateTime(2026, 12, 20, 14, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 12, 20, 16, 0, 0, DateTimeKind.Utc);
        var day2 = LocalDateRangeResolver.RangeUtc(new DateOnly(2026, 12, 21), Shanghai);

        Assert.False(LocalDateRangeResolver.Intersects(startUtc, endUtc, day2.StartUtc, day2.NextStartUtc));
    }

    [Fact]
    public void 上海自然日区间是左闭右开的UTC区间()
    {
        var (start, next) = LocalDateRangeResolver.RangeUtc(new DateOnly(2026, 12, 20), Shanghai);
        Assert.Equal(new DateTime(2026, 12, 19, 16, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(new DateTime(2026, 12, 20, 16, 0, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void 无法识别的时区抛出参数异常()
    {
        Assert.Throws<ArgumentException>(() => LocalDateRangeResolver.ResolveTimeZone("Not/AZone"));
    }

    [Fact]
    public void 夏时制切换日的自然日区间仍为24小时()
    {
        var ny = LocalDateRangeResolver.ResolveTimeZone("America/New_York");
        var (start, next) = LocalDateRangeResolver.RangeUtc(new DateOnly(2026, 3, 8), ny); // 夏令时开始
        Assert.Equal(TimeSpan.FromHours(23), next - start);
    }
}
