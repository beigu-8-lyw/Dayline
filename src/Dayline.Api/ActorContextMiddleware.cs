using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Common;

public sealed class ActorContextMiddleware
{
    private readonly RequestDelegate _next;
    public ActorContextMiddleware(RequestDelegate next) => _next = next;

    public static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    public async Task InvokeAsync(HttpContext http, DaylineDbContext db, TimeProvider clock)
    {
        if (AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization, out var header)
            && header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            && header.Parameter is { Length: 43 } token)
        {
            var hash = HashToken(token);
            var now = clock.GetUtcNow().UtcDateTime;
            var actor = await db.UserSessions.AsNoTracking()
                .Where(s => s.TokenHash == hash && s.RevokedAt == null && s.ExpiresAt > now)
                .Select(s => new ActorContext
                {
                    SessionId = s.Id, UserId = s.UserId, IsAuthenticated = true, TimeZone = s.User.TimeZone
                }).SingleOrDefaultAsync(http.RequestAborted);
            if (actor != null) http.SetActor(actor);
        }
        await _next(http);
    }
}
