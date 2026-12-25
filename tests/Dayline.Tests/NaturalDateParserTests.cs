using Dayline.Domain.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>UC28 自然语言日期解析（AT-UC28、BR15）。</summary>
public class NaturalDateParserTests
{
    private static readonly DateOnly Ref = new(2026, 12, 20); // 周日

    [Theory]
    [InlineData("今天", 0)]
    [InlineData("明天", 1)]
    [InlineData("后天", 2)]
    [InlineData("大后天", 3)]
    [InlineData("3天后", 3)]
    [InlineData("today", 0)]
    [InlineData("tomorrow", 1)]
    [InlineData("in 3 days", 3)]
    public void 相对日偏移(string text, int offset)
    {
        var r = NaturalDateParser.Parse(text, Ref);
        Assert.Equal(DateParseStatus.RESOLVED, r.Status);
        Assert.Equal(Ref.AddDays(offset), r.ResolvedDate);
    }

    [Theory]
    [InlineData("两周后")]
    [InlineData("in two weeks")]
    [InlineData("2 weeks later")]
    public void 两周后中英文同义得到同一天(string text)
    {
        var r = NaturalDateParser.Parse(text, Ref);
        Assert.Equal(DateParseStatus.RESOLVED, r.Status);
        Assert.Equal(Ref.AddDays(14), r.ResolvedDate);
    }

    [Theory]
    [InlineData("本月最后一个周三")]
    [InlineData("the last Wednesday of the month")]
    public void 本月最后一个周三中英文同义(string text)
    {
        var r = NaturalDateParser.Parse(text, Ref);
        Assert.Equal(DateParseStatus.RESOLVED, r.Status);
        Assert.Equal(new DateOnly(2026, 12, 30), r.ResolvedDate); // 2026-12 最后一个周三是 12-30
    }

    [Fact]
    public void 下周三()
    {
        // Ref 是 2026-12-20 周日；本周从 12-14(一) 起，下周从 12-21(一) 起 → 下周三 = 12-23
        Assert.Equal(new DateOnly(2026, 12, 23), NaturalDateParser.Parse("下周三", Ref).ResolvedDate);
        Assert.Equal(new DateOnly(2026, 12, 23), NaturalDateParser.Parse("next Wednesday", Ref).ResolvedDate);
    }

    [Fact]
    public void 歧义的周X返回AMBIGUOUS与两个候选()
    {
        var r = NaturalDateParser.Parse("周五", Ref);
        Assert.Equal(DateParseStatus.AMBIGUOUS, r.Status);
        Assert.Null(r.ResolvedDate);
        Assert.Equal(2, r.Candidates.Count);
        Assert.Contains(r.Candidates, c => c.Date == new DateOnly(2026, 12, 18)); // 本周五
        Assert.Contains(r.Candidates, c => c.Date == new DateOnly(2026, 12, 25)); // 下周五
    }

    [Fact]
    public void 无法识别返回UNRECOGNIZED且不猜测()
    {
        Assert.Equal(DateParseStatus.UNRECOGNIZED, NaturalDateParser.Parse("乱码", Ref).Status);
        Assert.Equal(DateParseStatus.UNRECOGNIZED, NaturalDateParser.Parse("近期", Ref).Status);
        Assert.Equal(DateParseStatus.UNRECOGNIZED, NaturalDateParser.Parse("", Ref).Status);
        Assert.Null(NaturalDateParser.Parse("近期", Ref).ResolvedDate);
    }

    [Fact]
    public void 不存在的日期返回UNRECOGNIZED()
    {
        Assert.Equal(DateParseStatus.UNRECOGNIZED, NaturalDateParser.Parse("2026-02-30", Ref).Status);
        Assert.Equal(DateParseStatus.UNRECOGNIZED, NaturalDateParser.Parse("2月30日", Ref).Status);
    }

    [Theory]
    [InlineData("2026-12-25", 2026, 12, 25)]
    [InlineData("12月25日", 2026, 12, 25)]
    [InlineData("Dec 25", 2026, 12, 25)]
    [InlineData("December 25, 2026", 2026, 12, 25)]
    public void 显式日期(string text, int y, int m, int d)
    {
        var r = NaturalDateParser.Parse(text, Ref);
        Assert.Equal(DateParseStatus.RESOLVED, r.Status);
        Assert.Equal(new DateOnly(y, m, d), r.ResolvedDate);
    }

    [Fact]
    public void 全角数字归一化()
    {
        Assert.Equal(new DateOnly(2026, 12, 25), NaturalDateParser.Parse("１２月２５日", Ref).ResolvedDate);
    }
}
