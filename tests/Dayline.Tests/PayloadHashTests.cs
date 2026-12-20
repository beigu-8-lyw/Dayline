using Dayline.Domain.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>幂等发布摘要的规范化（设计 §9.4）。</summary>
public class PayloadHashTests
{
    [Fact]
    public void 接收人顺序与重复不影响摘要()
    {
        var p = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var t = new DateTime(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc);
        var h1 = PayloadHash.Compute(p, " 标题 ", t, t.AddHours(1), "TARGETED_MEMBERS", new[] { a, b });
        var h2 = PayloadHash.Compute(p, "标题", t, t.AddHours(1), "TARGETED_MEMBERS", new[] { b, a, a });
        Assert.Equal(h1, h2);
    }

    [Fact]
    public void 任一字段不同则摘要不同()
    {
        var p = Guid.NewGuid();
        var t = new DateTime(2026, 12, 20, 8, 0, 0, DateTimeKind.Utc);
        var h1 = PayloadHash.Compute(p, "标题", t, t.AddHours(1), "ALL_MEMBERS", Array.Empty<Guid>());
        var h2 = PayloadHash.Compute(p, "标题2", t, t.AddHours(1), "ALL_MEMBERS", Array.Empty<Guid>());
        Assert.NotEqual(h1, h2);
    }
}
