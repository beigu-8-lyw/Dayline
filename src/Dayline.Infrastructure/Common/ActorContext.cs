namespace Dayline.Api.Common;

public sealed class ActorContext
{
    public Guid SessionId { get; init; }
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
