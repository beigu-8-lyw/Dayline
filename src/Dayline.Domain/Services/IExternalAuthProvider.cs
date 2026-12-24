namespace Dayline.Domain.Services;

/// <summary>经外部身份提供方校验后的稳定身份声明。</summary>
public sealed record ExternalUserPrincipal(
    string Issuer,
    string Subject,
    string DisplayName,
    string? Email = null);

/// <summary>
/// 预留的第三方身份认证扩展接口。
/// 默认未接入具体外部平台时 IsConfigured 为 false；后续接入任意 OAuth2/OIDC 提供方时实现本接口并注册至 DI 即可复用 AuthIdentity 绑定与业务会话签发。
/// </summary>
public interface IExternalAuthProvider
{
    bool IsConfigured { get; }

    Task<ExternalUserPrincipal?> VerifyAsync(string provider, string externalToken, CancellationToken ct = default);
}

public sealed class UnconfiguredExternalAuthProvider : IExternalAuthProvider
{
    public bool IsConfigured => false;

    public Task<ExternalUserPrincipal?> VerifyAsync(string provider, string externalToken, CancellationToken ct = default)
        => Task.FromResult<ExternalUserPrincipal?>(null);
}
