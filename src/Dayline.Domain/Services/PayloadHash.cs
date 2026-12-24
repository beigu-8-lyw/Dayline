using System.Security.Cryptography;
using System.Text;

namespace Dayline.Domain.Services;

/// <summary>
/// 共享日程发布的规范化摘要（设计 §9.4）。
/// 覆盖 projectId、trim(title)、UTC 起止时刻、scope 及升序去重 recipientIds。
/// </summary>
public static class PayloadHash
{
    public static string Compute(
        Guid projectId,
        string title,
        DateTime startAtUtc,
        DateTime endAtUtc,
        string scope,
        IEnumerable<Guid> recipientIds)
    {
        var ids = recipientIds.Select(x => x.ToString("D")).Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal);
        var canonical = string.Join("|",
            projectId.ToString("D"),
            title.Trim(),
            startAtUtc.ToString("O"),
            endAtUtc.ToString("O"),
            scope,
            string.Join(",", ids));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>共享项目创建的规范化摘要（设计 §8.3）：覆盖 trim(title)。</summary>
    public static string ComputeProject(string title)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(title.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
