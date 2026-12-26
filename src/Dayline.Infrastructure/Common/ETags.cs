using System.Globalization;

namespace Dayline.Api.Common;

/// <summary>ETag 与 If-Match 约定：强 ETag 为版本号的引号形式（"1"）。</summary>
public static class ETags
{
    public static string Format(long version) => $"\"{version}\"";

    /// <summary>解析 If-Match；不合法或缺失返回 null。</summary>
    public static long? Parse(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch)) return null;
        var v = ifMatch.Trim();
        if (v.StartsWith("W/", StringComparison.OrdinalIgnoreCase)) v = v[2..];
        v = v.Trim('"');
        return long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    public static bool Matches(string? ifMatch, long currentVersion)
        => Parse(ifMatch) is { } v && v == currentVersion;
}
