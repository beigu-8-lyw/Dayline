namespace Dayline.Api.Common;

/// <summary>
/// 当前请求的调用者上下文（设计 §1.2 ActorContext）。
/// 本模块（C）只实现日程相关接口；身份与会话属 A 的账号构件，
/// 此处先以开发用请求头 X-Actor-Id / X-Actor-TimeZone 代替会话中间件，
/// 接入真实会话后由认证中间件填充同一结构。
/// </summary>
public sealed class ActorContext
{
    public Guid UserId { get; init; }
    public string TimeZone { get; init; } = "Asia/Shanghai";
    public bool IsAuthenticated { get; init; }
}

public static class ActorContextExtensions
{
    private const string ItemKey = "Dayline.Actor";

    public static void SetActor(this HttpContext http, ActorContext actor) => http.Items[ItemKey] = actor;

    public static ActorContext? GetActor(this HttpContext http)
        => http.Items.TryGetValue(ItemKey, out var o) ? o as ActorContext : null;
}

public sealed class ActorContextMiddleware
{
    private readonly RequestDelegate _next;
    public ActorContextMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext http)
    {
        var id = http.Request.Headers["X-Actor-Id"].FirstOrDefault();
        var tz = http.Request.Headers["X-Actor-TimeZone"].FirstOrDefault();
        if (Guid.TryParse(id, out var userId))
        {
            http.SetActor(new ActorContext
            {
                UserId = userId,
                IsAuthenticated = true,
                TimeZone = string.IsNullOrWhiteSpace(tz) ? "Asia/Shanghai" : tz!
            });
        }
        await _next(http);
    }
}
