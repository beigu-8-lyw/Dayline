using System.Text.Json;
using Dayline.Api.Common;
using Dayline.Api.Services;
using Xunit;

namespace Dayline.Tests;

/// <summary>UC28 /dates/parse API 层：响应体结构（设计 §7.3）。</summary>
public class DateParseServiceTests
{
    private static readonly ActorContext ActorA = new() { UserId = TestDb.UserA, IsAuthenticated = true, TimeZone = "Asia/Shanghai" };

    private static JsonElement Body(object value) => JsonSerializer.SerializeToElement(value);

    [Fact]
    public async Task 解析成功返回RESOLVED与日期()
    {
        var svc = new DateParseService();
        var p = await ResultProbe.ExecuteAsync(svc.Parse(Body(new { text = "两周后", refDate = "2026-12-20", timeZone = "Asia/Shanghai" }), ActorA));
        Assert.Equal(200, p.Status);
        Assert.Equal("RESOLVED", p.Json.GetProperty("status").GetString());
        Assert.Equal("2027-01-03", p.Json.GetProperty("resolvedDate").GetString());
    }

    [Fact]
    public async Task 歧义输入返回AMBIGUOUS与候选()
    {
        var svc = new DateParseService();
        var p = await ResultProbe.ExecuteAsync(svc.Parse(Body(new { text = "周五", refDate = "2026-12-20", timeZone = "Asia/Shanghai" }), ActorA));
        Assert.Equal("AMBIGUOUS", p.Json.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, p.Json.GetProperty("resolvedDate").ValueKind);
        Assert.True(p.Json.GetProperty("candidates").GetArrayLength() >= 2);
    }

    [Fact]
    public async Task 无法识别返回UNRECOGNIZED()
    {
        var svc = new DateParseService();
        var p = await ResultProbe.ExecuteAsync(svc.Parse(Body(new { text = "乱码", refDate = "2026-12-20", timeZone = "Asia/Shanghai" }), ActorA));
        Assert.Equal("UNRECOGNIZED", p.Json.GetProperty("status").GetString());
    }

    [Fact]
    public async Task 无效时区返回422()
    {
        var svc = new DateParseService();
        var p = await ResultProbe.ExecuteAsync(svc.Parse(Body(new { text = "明天", refDate = "2026-12-20", timeZone = "Invalid/Zone" }), ActorA));
        Assert.Equal(422, p.Status);
    }
}
