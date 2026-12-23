using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;

public sealed class AccountService(
    DaylineDbContext db,
    TimeProvider clock,
    IPasswordHasher<AppUser> hasher,
    IExternalAuthProvider externalAuth)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static readonly Regex Username = new(@"\A[a-zA-Z0-9_]{3,32}\z", RegexOptions.NonBacktracking);

    public static string? Normalize(string? value)
        => value?.Trim() is string name && Username.IsMatch(name) ? name.ToLowerInvariant() : null;

    private static bool ValidZone(string zone)
        => zone.Length is > 0 and <= 100 && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _);

    private static IResult Invalid(string message, string field)
        => Results.BadRequest(new ErrorBody("VALIDATION_ERROR", message, new() { [field] = [message] },
            Guid.NewGuid().ToString("N")));

    private static UserProfileDto Profile(AppUser u)
        => new(u.Id, u.DisplayName, u.Email, u.TimeZone, u.LoginName, u.Version);

    public async Task<IResult> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var name = Normalize(req.LoginName);
        if (name == null) return Invalid("用户名需为 3–32 位英文字母、数字或下划线。", "loginName");
        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length is < 8 or > 128)
            return Invalid("密码需为 8–128 位，不能全为空白。", "password");
        var zone = req.TimeZone?.Trim() ?? "Asia/Shanghai";
        if (!ValidZone(zone)) return Invalid("无法识别该时区。", "timeZone");
        if (req.DeviceName?.Length > 100) return Invalid("设备名不能超过 100 字符。", "deviceName");

        static IResult Taken() => ApiErrors.Conflict("该用户名已被注册。", "ACCOUNT_EXISTS");
        if (await db.AppUsers.AnyAsync(u => u.LoginName == name, ct)) return Taken();

        var user = new AppUser
        {
            Id = Guid.NewGuid(), LoginName = name, DisplayName = name,
            TimeZone = zone, CreatedAt = Now, Version = 1
        };
        user.PasswordHash = hasher.HashPassword(user, req.Password);
        db.AppUsers.Add(user);
        try
        {
            return await IssueAsync(user, req.DeviceName, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains("UQ_AppUser_LoginName", StringComparison.Ordinal))
        {
            return Taken();
        }
    }

    public async Task<IResult> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        static IResult Denied() => Results.Json(new ErrorBody("INVALID_CREDENTIALS", "用户名或密码错误。",
            null, Guid.NewGuid().ToString("N")), statusCode: 401);
        if (req.DeviceName?.Length > 100) return Invalid("设备名不能超过 100 字符。", "deviceName");
        var name = Normalize(req.LoginName);
        if (name == null || req.Password is not { Length: >= 8 and <= 128 }) return Denied();
        var user = await db.AppUsers.SingleOrDefaultAsync(u => u.LoginName == name, ct);
        if (user?.PasswordHash == null) return Denied();
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
        if (result == PasswordVerificationResult.Failed) return Denied();
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, req.Password);
        return await IssueAsync(user, req.DeviceName, ct);
    }

    /// <summary>预留第三方登录交换会话入口：通过 IExternalAuthProvider 校验外部凭证并绑定或复用 AuthIdentity。</summary>
    public async Task<IResult> LoginExternalAsync(ExternalLoginRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Provider)) return Invalid("请指定第三方认证标识。", "provider");
        if (string.IsNullOrWhiteSpace(req.ExternalToken)) return Invalid("请提供第三方认证凭证。", "externalToken");
        var zone = req.TimeZone?.Trim() ?? "Asia/Shanghai";
        if (!ValidZone(zone)) return Invalid("无法识别该时区。", "timeZone");
        if (req.DeviceName?.Length > 100) return Invalid("设备名不能超过 100 字符。", "deviceName");
        if (!externalAuth.IsConfigured)
            return Results.Json(new ErrorBody("EXTERNAL_AUTH_NOT_CONFIGURED", "第三方登录扩展接口已预留，当前环境未启用外部身份提供方。",
                null, Guid.NewGuid().ToString("N")), statusCode: 501);

        var principal = await externalAuth.VerifyAsync(req.Provider.Trim(), req.ExternalToken.Trim(), ct);
        if (principal == null || string.IsNullOrWhiteSpace(principal.Issuer) || string.IsNullOrWhiteSpace(principal.Subject))
            return Results.Json(new ErrorBody("INVALID_EXTERNAL_TOKEN", "第三方身份凭证无效或已过期。",
                null, Guid.NewGuid().ToString("N")), statusCode: 401);

        var identity = await db.AuthIdentities.Include(x => x.User)
            .SingleOrDefaultAsync(x => x.Issuer == principal.Issuer && x.Subject == principal.Subject, ct);
        AppUser user;
        if (identity != null)
        {
            user = identity.User;
            if (string.IsNullOrWhiteSpace(user.Email) && !string.IsNullOrWhiteSpace(principal.Email))
                user.Email = principal.Email.Trim();
        }
        else
        {
            var display = principal.DisplayName?.Trim();
            if (string.IsNullOrEmpty(display)) display = "用户";
            if (display.Length > 100) display = display[..100];
            user = new AppUser
            {
                Id = Guid.NewGuid(),
                DisplayName = display,
                Email = string.IsNullOrWhiteSpace(principal.Email) ? null : principal.Email.Trim(),
                TimeZone = zone,
                CreatedAt = Now,
                Version = 1
            };
            db.AppUsers.Add(user);
            db.AuthIdentities.Add(new AuthIdentity
            {
                Issuer = principal.Issuer,
                Subject = principal.Subject,
                UserId = user.Id,
                User = user,
                BoundAt = Now
            });
        }

        try
        {
            return await IssueAsync(user, req.DeviceName, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            var winner = await db.AuthIdentities.Include(x => x.User)
                .SingleAsync(x => x.Issuer == principal.Issuer && x.Subject == principal.Subject, ct);
            return await IssueAsync(winner.User, req.DeviceName, ct);
        }
    }

    private async Task<IResult> IssueAsync(AppUser user, string? device, CancellationToken ct)
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = Now;
        var session = new UserSession
        {
            Id = Guid.NewGuid(), User = user, DeviceName = device?.Trim(),
            TokenHash = ActorContextMiddleware.HashToken(token), CreatedAt = now, ExpiresAt = now.AddDays(7)
        };
        db.UserSessions.Add(session);
        // 新账号和会话在同一次 SaveChanges 事务中提交。
        await db.SaveChangesAsync(ct);
        return Results.Json(new AuthSessionResponse(token, session.ExpiresAt, Profile(user)), statusCode: 201);
    }

    public async Task<IResult> ProfileAsync(HttpContext http, PatchProfileRequest? patch, CancellationToken ct)
    {
        var actor = http.GetActor();
        if (actor == null) return ApiErrors.Unauthenticated();
        var user = await db.AppUsers.SingleOrDefaultAsync(u => u.Id == actor.UserId, ct);
        if (user == null) return ApiErrors.Unauthenticated();
        if (patch != null)
        {
            if (http.Request.Headers.IfMatch.ToString() != ETags.Format(user.Version))
                return ApiErrors.PreconditionFailed();
            if (patch.DisplayName == null && patch.TimeZone == null)
                return Invalid("请提供显示名或时区。", "displayName");
            var display = patch.DisplayName?.Trim() ?? user.DisplayName;
            var zone = patch.TimeZone?.Trim() ?? user.TimeZone;
            if (display.Length is 0 or > 100 || display.Any(char.IsControl))
                return Invalid("显示名需为 1–100 个可显示字符。", "displayName");
            if (!ValidZone(zone)) return Invalid("无法识别该时区。", "timeZone");
            user.DisplayName = display;
            user.TimeZone = zone;
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { return ApiErrors.PreconditionFailed(); }
        }
        http.Response.Headers.ETag = ETags.Format(user.Version);
        return Results.Ok(Profile(user));
    }

    public async Task<IResult> SessionsAsync(ActorContext actor, CancellationToken ct)
    {
        var now = Now;
        return Results.Ok(await db.UserSessions
            .Where(s => s.UserId == actor.UserId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new { s.Id, s.DeviceName, s.CreatedAt, s.ExpiresAt, IsCurrent = s.Id == actor.SessionId })
            .ToListAsync(ct));
    }

    public async Task<IResult> RevokeAsync(ActorContext actor, Guid? otherId, CancellationToken ct)
    {
        if (otherId == actor.SessionId) return ApiErrors.Conflict("请使用退出登录结束当前会话。");
        var id = otherId ?? actor.SessionId;
        var now = Now;
        var session = await db.UserSessions.SingleOrDefaultAsync(s => s.Id == id &&
            s.UserId == actor.UserId && s.RevokedAt == null && s.ExpiresAt > now, ct);
        if (session == null) return ApiErrors.NotFound();
        session.RevokedAt = now;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
