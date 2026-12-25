using System.Text.Json;
using Dayline.Api.Common;
using Dayline.Domain.Services;

namespace Dayline.Api.Services;

/// <summary>
/// UC28 日期解析（设计 §7.3）：POST /dates/parse 接收 {text, refDate, timeZone}，
/// 返回 {status, resolvedDate?, candidates, displayText, message}；只读，不写任何业务记录。
/// </summary>
public sealed class DateParseService
{
    public IResult Parse(JsonElement body, ActorContext actor)
    {
        string? text = body.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        DateOnly refDate;
        if (body.TryGetProperty("refDate", out var rd) && rd.ValueKind == JsonValueKind.String
            && DateOnly.TryParse(rd.GetString(), out var parsed))
            refDate = parsed;
        else
        {
            var tz = LocalDateRangeResolver.ResolveTimeZone(actor.TimeZone);
            refDate = LocalDateRangeResolver.ToLocalDate(DateTime.UtcNow, tz);
        }

        var timeZoneId = body.TryGetProperty("timeZone", out var tzProp) && tzProp.ValueKind == JsonValueKind.String
            ? tzProp.GetString() : null;
        TimeZoneInfo? timeZone = null;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { timeZone = LocalDateRangeResolver.ResolveTimeZone(timeZoneId!); }
            catch (ArgumentException) { return ApiErrors.Validation("无法识别该时区。", "timeZone"); }
        }

        var result = NaturalDateParser.Parse(text, refDate, timeZone);
        return Results.Ok(new
        {
            status = result.Status.ToString(),
            resolvedDate = result.ResolvedDate?.ToString("yyyy-MM-dd"),
            candidates = result.Candidates.Select(c => new { date = c.Date.ToString("yyyy-MM-dd"), label = c.Label }),
            displayText = result.DisplayText,
            message = result.Message
        });
    }
}
