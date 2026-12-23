using System.Globalization;
using System.Threading.RateLimiting;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DaylineDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Dayline")
        ?? "Server=(localdb)\\MSSQLLocalDB;Database=Dayline;Trusted_Connection=True;TrustServerCertificate=True"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.TryAddScoped<IExternalAuthProvider, UnconfiguredExternalAuthProvider>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("credentials", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton(_ => PartitionedRateLimiter.Create<string, string>(name =>
    RateLimitPartition.GetFixedWindowLimiter(name, _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) })));
builder.Services.AddScoped<PersonalScheduleService>();
builder.Services.AddScoped<ScheduleCategoryService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<SharedScheduleService>();

var app = builder.Build();

if (args.Contains("--initialize-database"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
    Console.WriteLine(await db.Database.EnsureCreatedAsync()
        ? "已初始化 Dayline 数据库。" : "数据库已有表，未更改现有结构。");
    return;
}

app.UseRouting();
app.UseRateLimiter();
app.UseMiddleware<ActorContextMiddleware>();

var accounts = app.MapGroup("/api/v1");
accounts.AddEndpointFilter(async (ctx, next) =>
{
    ctx.HttpContext.Response.Headers.CacheControl = "no-store";
    return await next(ctx);
});
accounts.MapPost("/accounts", (RegisterRequest req, AccountService svc, CancellationToken ct)
    => svc.RegisterAsync(req, ct)).RequireRateLimiting("credentials");
accounts.MapPost("/sessions/password", async (LoginRequest req, AccountService svc,
    PartitionedRateLimiter<string> limiter, CancellationToken ct) =>
{
    using var lease = limiter.AttemptAcquire(AccountService.Normalize(req.LoginName) ?? "");
    if (!lease.IsAcquired) return Results.StatusCode(429);
    return await svc.LoginAsync(req, ct);
}).RequireRateLimiting("credentials");
accounts.MapPost("/sessions/external", (ExternalLoginRequest req, AccountService svc, CancellationToken ct)
    => svc.LoginExternalAsync(req, ct)).RequireRateLimiting("credentials");
accounts.MapGet("/me", (HttpContext http, AccountService svc, CancellationToken ct)
    => svc.ProfileAsync(http, null, ct));
accounts.MapPatch("/me", (HttpContext http, PatchProfileRequest req, AccountService svc, CancellationToken ct)
    => svc.ProfileAsync(http, req, ct));
accounts.MapGet("/sessions", async (HttpContext http, AccountService svc, CancellationToken ct)
    => http.GetActor() is { } actor ? await svc.SessionsAsync(actor, ct) : ApiErrors.Unauthenticated());
accounts.MapDelete("/sessions/current", async (HttpContext http, AccountService svc, CancellationToken ct)
    => http.GetActor() is { } actor ? await svc.RevokeAsync(actor, null, ct) : ApiErrors.Unauthenticated());
accounts.MapDelete("/sessions/{id:guid}", async (Guid id, HttpContext http, AccountService svc, CancellationToken ct)
    => http.GetActor() is { } actor ? await svc.RevokeAsync(actor, id, ct) : ApiErrors.Unauthenticated());

// ---------- 个人日程（UC20–UC24） ----------
app.MapGet("/api/v1/personal-schedules", async (HttpContext http, PersonalScheduleService svc,
    string? date, string? timeZone, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        return ApiErrors.Validation("date 必填，格式 YYYY-MM-DD。", "date");
    return await svc.ListAsync(actor, d, timeZone, ct);
});

app.MapPost("/api/v1/personal-schedules", async (HttpContext http, PersonalScheduleService svc,
    CreatePersonalScheduleRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.CreateAsync(actor, req, ct);
});

app.MapGet("/api/v1/personal-schedules/{id:guid}", async (HttpContext http, PersonalScheduleService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.GetAsync(actor, id, ct);
});

app.MapPatch("/api/v1/personal-schedules/{id:guid}", async (HttpContext http, PersonalScheduleService svc,
    Guid id, PatchPersonalScheduleRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.PatchAsync(actor, id, req, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
});

app.MapDelete("/api/v1/personal-schedules/{id:guid}", async (HttpContext http, PersonalScheduleService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.DeleteAsync(actor, id, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
});

app.MapPut("/api/v1/personal-schedules/{id:guid}/completion", async (HttpContext http, PersonalScheduleService svc,
    Guid id, CompletionRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.CompleteAsync(actor, id, req.Completed, ct);
});

// ---------- 日程分类（UC43） ----------
app.MapGet("/api/v1/schedule-categories", async (HttpContext http, ScheduleCategoryService svc, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.ListAsync(actor, ct);
});

app.MapPost("/api/v1/schedule-categories", async (HttpContext http, ScheduleCategoryService svc,
    ScheduleCategoryRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.CreateAsync(actor, req, ct);
});

app.MapPatch("/api/v1/schedule-categories/{id:guid}", async (HttpContext http, ScheduleCategoryService svc,
    Guid id, ScheduleCategoryRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.PatchAsync(actor, id, req, ct);
});

app.MapDelete("/api/v1/schedule-categories/{id:guid}", async (HttpContext http, ScheduleCategoryService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.DeleteAsync(actor, id, ct);
});

// ---------- 日程提醒（UC44–UC45） ----------
app.MapPost("/api/v1/personal-schedules/{id:guid}/reminders", async (HttpContext http, ReminderService svc,
    Guid id, CreateReminderRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.CreateAsync(actor, id, req, ct);
});

app.MapDelete("/api/v1/reminders/{id:guid}", async (HttpContext http, ReminderService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.DeleteAsync(actor, id, ct);
});

app.MapPost("/api/v1/reminders/claim", async (HttpContext http, ReminderService svc, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.ClaimAsync(actor, ct);
});

// ---------- 共享项目日程（UC34–UC39） ----------
app.MapGet("/api/v1/shared-projects/{p:guid}/schedules", async (HttpContext http, SharedScheduleService svc,
    Guid p, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.ListAsync(actor, p, ct);
});

app.MapPost("/api/v1/shared-projects/{p:guid}/schedules", async (HttpContext http, SharedScheduleService svc,
    Guid p, PublishSharedScheduleRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.PublishAsync(actor, p, req, http.Request.Headers["Idempotency-Key"].FirstOrDefault(), ct);
});

app.MapGet("/api/v1/shared-schedules/{id:guid}", async (HttpContext http, SharedScheduleService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    return actor is null ? ApiErrors.Unauthenticated() : await svc.GetAsync(actor, id, ct);
});

app.MapPatch("/api/v1/shared-schedules/{id:guid}", async (HttpContext http, SharedScheduleService svc,
    Guid id, PatchSharedScheduleRequest req, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.PatchAsync(actor, id, req, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
});

app.MapPut("/api/v1/shared-schedules/{id:guid}/completion", async (HttpContext http, SharedScheduleService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.CompleteAsync(actor, id, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
});

app.MapPut("/api/v1/shared-schedules/{id:guid}/cancellation", async (HttpContext http, SharedScheduleService svc,
    Guid id, CancellationToken ct) =>
{
    var actor = http.GetActor();
    if (actor is null) return ApiErrors.Unauthenticated();
    return await svc.CancelAsync(actor, id, http.Request.Headers.IfMatch.FirstOrDefault(), ct);
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>供 WebApplicationFactory 集成测试引用。</summary>
public partial class Program { }
