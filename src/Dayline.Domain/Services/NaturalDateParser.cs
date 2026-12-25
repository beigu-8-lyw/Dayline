using System.Text;
using System.Text.RegularExpressions;

namespace Dayline.Domain.Services;

public enum DateParseStatus
{
    RESOLVED,
    AMBIGUOUS,
    UNRECOGNIZED
}

/// <summary>一个候选日期（用于 AMBIGUOUS 状态）。</summary>
public sealed record DateCandidate(DateOnly Date, string Label);

/// <summary>日期解析结果（设计 §7.3 响应体）。</summary>
public sealed record DateParseResult(
    DateParseStatus Status,
    DateOnly? ResolvedDate,
    IReadOnlyList<DateCandidate> Candidates,
    string DisplayText,
    string Message);

/// <summary>
/// 纯确定性中英文自然语言日期解析引擎（UC28、BR15；设计 §7.3）。
/// 支持相对日偏移、相对周/月偏移、星期与序数星期、显式日期；
/// 有歧义返回 AMBIGUOUS，无法识别返回 UNRECOGNIZED，绝不静默猜测写入。
/// </summary>
public static class NaturalDateParser
{
    private static readonly string[] ChineseWeekdays = { "一", "二", "三", "四", "五", "六", "日" };
    private static readonly string[] EnglishWeekdays = { "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday" };
    private static readonly Dictionary<string, int> MonthNames = new()
    {
        ["jan"] = 1, ["january"] = 1, ["feb"] = 2, ["february"] = 2, ["mar"] = 3, ["march"] = 3,
        ["apr"] = 4, ["april"] = 4, ["may"] = 5, ["jun"] = 6, ["june"] = 6, ["jul"] = 7, ["july"] = 7,
        ["aug"] = 8, ["august"] = 8, ["sep"] = 9, ["sept"] = 9, ["september"] = 9, ["oct"] = 10,
        ["october"] = 10, ["nov"] = 11, ["november"] = 11, ["dec"] = 12, ["december"] = 12
    };

    public static DateParseResult Parse(string? text, DateOnly refDate, TimeZoneInfo? timeZone = null)
    {
        var raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0) return Unknown("请输入日期表达，或改用日历选择。");
        var s = Normalize(raw);
        if (s.Length == 0) return Unknown("请输入日期表达，或改用日历选择。");

        // ---------- 显式 ISO 日期 ----------
        var iso = Regex.Match(s, @"^(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})$");
        if (iso.Success) return TryDate(iso.Groups[1].Value, iso.Groups[2].Value, iso.Groups[3].Value, raw);

        // ---------- 中文显式：12月25日 / 12月25号 ----------
        var cn = Regex.Match(s, @"^(\d{1,2})\s*月\s*(\d{1,2})\s*[日号]?$");
        if (cn.Success) return TryDate(refDate.Year.ToString(), cn.Groups[1].Value, cn.Groups[2].Value, raw);

        // ---------- 英文显式：Dec 25 / December 25, 2026 ----------
        var en = Regex.Match(s, @"^([a-z]+)\.?\s+(\d{1,2})(?:st|nd|rd|th)?(?:,?\s+(\d{4}))?$");
        if (en.Success && MonthNames.TryGetValue(en.Groups[1].Value, out var month))
            return TryDate(en.Groups[3].Success ? en.Groups[3].Value : refDate.Year.ToString(), month.ToString(), en.Groups[2].Value, raw);

        // ---------- 相对日偏移 ----------
        switch (s)
        {
            case "今天": case "今日": case "today": return Resolved(refDate, raw);
            case "明天": case "明日": case "tomorrow": return Resolved(refDate.AddDays(1), raw);
            case "后天": return Resolved(refDate.AddDays(2), raw);
            case "大后天": return Resolved(refDate.AddDays(3), raw);
            case "day after tomorrow": return Resolved(refDate.AddDays(2), raw);
        }
        var dayOffset = Regex.Match(s, @"^(\d{1,3})\s*天后$");
        if (dayOffset.Success) return Resolved(refDate.AddDays(int.Parse(dayOffset.Groups[1].Value)), raw);
        var enDays = Regex.Match(s, @"^(?:in\s+)?(\d{1,3})\s*days?(?:\s+later)?$");
        if (enDays.Success) return Resolved(refDate.AddDays(int.Parse(enDays.Groups[1].Value)), raw);

        // ---------- 相对周/月偏移 ----------
        if (Regex.IsMatch(s, @"^(下个?月|next month)\s*(今天|today)?$") && (s.Contains("今天") || s.Contains("today")))
            return Resolved(refDate.AddMonths(1), raw);
        var cnWeeks = Regex.Match(s, @"^([零一二两三四五六七八九十]+)\s*周后$");
        if (cnWeeks.Success && ChineseNumber(cnWeeks.Groups[1].Value) is int cw)
            return Resolved(refDate.AddDays(7 * cw), raw);
        var cnWeeks2 = Regex.Match(s, @"^([零一二两三四五六七八九十]+)\s*个?\s*星期后$");
        if (cnWeeks2.Success && ChineseNumber(cnWeeks2.Groups[1].Value) is int cw2)
            return Resolved(refDate.AddDays(7 * cw2), raw);
        var enWeeks = Regex.Match(s, @"^(?:in\s+)?(\d{1,2})\s*weeks?(?:\s+later)?$");
        if (enWeeks.Success) return Resolved(refDate.AddDays(7 * int.Parse(enWeeks.Groups[1].Value)), raw);
        if (s is "in two weeks" or "two weeks later" or "2 weeks later") return Resolved(refDate.AddDays(14), raw);
        if (s is "next week" or "下周") return AmbiguousWeek(refDate, raw, "下周");

        // ---------- 序数星期：本月最后一个周三 ----------
        var cnLast = Regex.Match(s, @"^(?:本月|这个月)?\s*最后(?:一)?个?\s*(?:周|星期|礼拜)([一二三四五六日天])$");
        if (cnLast.Success) return Resolved(LastWeekdayOfMonth(refDate, WeekdayIndex(cnLast.Groups[1].Value)), raw);
        var enLast = Regex.Match(s, @"^(?:the\s+)?last\s+(" + string.Join("|", EnglishWeekdays) + @")\s+of\s+(?:the\s+)?(?:this\s+)?month$");
        if (enLast.Success) return Resolved(LastWeekdayOfMonth(refDate, Array.IndexOf(EnglishWeekdays, enLast.Groups[1].Value) + 1), raw);

        // ---------- 星期（明确本周/下周） ----------
        var cnNext = Regex.Match(s, @"^下(?:个)?(?:周|星期|礼拜)([一二三四五六日天])$");
        if (cnNext.Success) return Resolved(NextWeekStart(refDate).AddDays(WeekdayIndex(cnNext.Groups[1].Value) - 1), raw);
        var cnThis = Regex.Match(s, @"^(?:本|这个?)(?:周|星期|礼拜)([一二三四五六日天])$");
        if (cnThis.Success) return Resolved(StartOfWeek(refDate).AddDays(WeekdayIndex(cnThis.Groups[1].Value) - 1), raw);
        var enNext = Regex.Match(s, @"^next\s+(" + string.Join("|", EnglishWeekdays) + @")$");
        if (enNext.Success) return Resolved(NextWeekStart(refDate).AddDays(Array.IndexOf(EnglishWeekdays, enNext.Groups[1].Value)), raw);
        var enThis = Regex.Match(s, @"^this\s+(" + string.Join("|", EnglishWeekdays) + @")$");
        if (enThis.Success) return Resolved(StartOfWeek(refDate).AddDays(Array.IndexOf(EnglishWeekdays, enThis.Groups[1].Value)), raw);

        // ---------- 歧义：周X / 星期X / 英文星期（本周或下周不明确） ----------
        var cnBare = Regex.Match(s, @"^(?:周|星期|礼拜)([一二三四五六日天])$");
        if (cnBare.Success) return AmbiguousWeekday(refDate, WeekdayIndex(cnBare.Groups[1].Value), raw);
        var enBare = Regex.Match(s, @"^(" + string.Join("|", EnglishWeekdays) + @")$");
        if (enBare.Success) return AmbiguousWeekday(refDate, Array.IndexOf(EnglishWeekdays, enBare.Groups[1].Value) + 1, raw);

        // ---------- 歧义/无法识别 ----------
        if (s is "下周某个时候" or "近期" or "最近" or "sometime next week" or "soon")
            return Unknown("该表达无法确定具体日期，请重新输入或改用日历。");

        return Unknown("无法识别该日期表达，请重新输入或改用日历。");
    }

    // ---------- 辅助 ----------

    private static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            if (ch is >= '\uFF10' and <= '\uFF19') sb.Append((char)('0' + (ch - '\uFF10')));
            else if (ch == '\u3000') sb.Append(' ');
            else sb.Append(ch);
        }
        return Regex.Replace(sb.ToString().Trim(), @"\s+", " ").ToLowerInvariant();
    }

    private static int WeekdayIndex(string ch) => ch switch
    {
        "一" => 1, "二" => 2, "三" => 3, "四" => 4, "五" => 5, "六" => 6, "日" or "天" => 7,
        _ => 0
    };

    /// <summary>周一为一周之始。</summary>
    private static DateOnly StartOfWeek(DateOnly d)
        => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    private static DateOnly NextWeekStart(DateOnly d) => StartOfWeek(d).AddDays(7);

    private static DateOnly LastWeekdayOfMonth(DateOnly d, int isoWeekday)
    {
        var last = new DateOnly(d.Year, d.Month, DateTime.DaysInMonth(d.Year, d.Month));
        var diff = ((int)last.DayOfWeek + 6) % 7 + 1; // ISO weekday 1..7
        var back = (diff - isoWeekday + 7) % 7;
        return last.AddDays(-back);
    }

    private static int? ChineseNumber(string s)
    {
        if (s.Length == 0) return null;
        var map = new Dictionary<char, int> { ['零'] = 0, ['一'] = 1, ['二'] = 2, ['两'] = 2, ['三'] = 3, ['四'] = 4, ['五'] = 5, ['六'] = 6, ['七'] = 7, ['八'] = 8, ['九'] = 9 };
        if (s == "十") return 10;
        if (s.Contains('十'))
        {
            var parts = s.Split('十');
            if (parts.Length != 2) return null;
            int tens = parts[0].Length == 0 ? 1 : (map.TryGetValue(parts[0][0], out var t) ? t : -1);
            int ones = parts[1].Length == 0 ? 0 : (map.TryGetValue(parts[1][0], out var o) ? o : -1);
            if (tens < 0 || ones < 0) return null;
            return tens * 10 + ones;
        }
        return s.Length == 1 && map.TryGetValue(s[0], out var v) ? v : null;
    }

    private static string Describe(DateOnly d)
    {
        var wd = ((int)d.DayOfWeek + 6) % 7;
        return $"{d:yyyy-MM-dd} 周{ChineseWeekdays[wd]}";
    }

    private static DateParseResult Resolved(DateOnly d, string raw)
        => new(DateParseStatus.RESOLVED, d, Array.Empty<DateCandidate>(), Describe(d), $"已解析为 {d:yyyy-MM-dd}");

    private static DateParseResult Unknown(string message)
        => new(DateParseStatus.UNRECOGNIZED, null, Array.Empty<DateCandidate>(), "", message);

    private static DateParseResult AmbiguousWeekday(DateOnly refDate, int isoWeekday, string raw)
    {
        var thisWeek = StartOfWeek(refDate).AddDays(isoWeekday - 1);
        var nextWeek = thisWeek.AddDays(7);
        var candidates = new[]
        {
            new DateCandidate(thisWeek, $"本周{ChineseWeekdays[isoWeekday - 1]}（{thisWeek:yyyy-MM-dd}）"),
            new DateCandidate(nextWeek, $"下周{ChineseWeekdays[isoWeekday - 1]}（{nextWeek:yyyy-MM-dd}）")
        };
        return new(DateParseStatus.AMBIGUOUS, null, candidates,
            $"{Describe(thisWeek)} 或 {Describe(nextWeek)}",
            "日期有歧义：请选择具体候选日期，或改用日历。");
    }

    private static DateParseResult AmbiguousWeek(DateOnly refDate, string raw, string label)
    {
        var start = NextWeekStart(refDate);
        var candidates = Enumerable.Range(0, 7)
            .Select(i => new DateCandidate(start.AddDays(i), $"下{ChineseWeekdays[i]}（{start.AddDays(i):yyyy-MM-dd}）"))
            .ToArray();
        return new(DateParseStatus.AMBIGUOUS, null, candidates,
            $"下周（{start:yyyy-MM-dd} 起）",
            "日期有歧义：请选择具体候选日期，或改用日历。");
    }

    private static DateParseResult TryDate(string yearText, string monthText, string dayText, string raw)
    {
        if (!int.TryParse(yearText, out var y) || !int.TryParse(monthText, out var m) || !int.TryParse(dayText, out var d))
            return Unknown("无法识别该日期表达，请重新输入或改用日历。");
        if (y < 1900 || y > 2200 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m))
            return Unknown("该日期不存在，请重新输入。");
        return Resolved(new DateOnly(y, m, d), raw);
    }
}
