namespace Dayline.Domain.Entities;

/// <summary>
/// 带乐观锁版本号的实体。版本由 DaylineDbContext 在保存时自增，
/// 并作为并发令牌（对应 SQL Server rowversion 的语义）。
/// </summary>
public interface IVersioned
{
    long Version { get; set; }
}
