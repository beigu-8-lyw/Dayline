namespace Dayline.Domain.Entities;

/// <summary>
/// 幂等请求回执（SRS 表 19 RequestReceipt）。主键 (UserId, Operation, RequestKey)。
/// 共享日程发布在同事务内写入，用于相同 Idempotency-Key 的重试去重。
/// </summary>
public class RequestReceipt
{
    public Guid UserId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string RequestKey { get; set; } = string.Empty;
    /// <summary>规范化请求参数的 SHA-256 摘要（十六进制）。</summary>
    public string PayloadHash { get; set; } = string.Empty;
    /// <summary>成功创建的资源标识（目标表由 Operation 决定，如 SharedSchedule / SharedProject）。</summary>
    public Guid ResourceId { get; set; }
    public DateTime CreatedAt { get; set; }
}
