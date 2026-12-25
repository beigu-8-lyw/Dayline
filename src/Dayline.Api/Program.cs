using System.Threading.RateLimiting;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dayline.Api;
using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Api.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
if (args.Contains("--probe"))
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/health");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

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
builder.Services.AddScoped<TaskService>();
builder.Services.AddHostedService<RecurrenceWorker>();
builder.Services.AddScoped<PersonalScheduleService>();
builder.Services.AddScoped<ScheduleCategoryService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<SharedScheduleService>();
builder.Services.AddScoped<SharedProjectService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<DateParseService>();
builder.Services.AddScoped<SmartViewService>();

var app = builder.Build();

if (args.Contains("--initialize-database"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine("Dayline 数据库迁移已完成。");
    return;
}

if (builder.Configuration["TrustedProxy"] is { Length: > 0 } proxy)
{
    var options = new ForwardedHeadersOptions
    {
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
            | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1
    };
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    app.UseForwardedHeaders(options);
}
app.UseRouting();
app.UseRateLimiter();
app.UseMiddleware<ActorContextMiddleware>();
app.MapTasks();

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

app.MapPersonalSchedules();
app.MapSearchAndDates();
app.MapSmartViews();

// ---------- 共享项目与成员邀请（UC31–UC33） ----------
app.MapSharedProjects();

// ---------- 共享项目日程（UC34–UC39） ----------
app.MapSharedSchedules();

app.MapGet("/health", async (DaylineDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();

/// <summary>供 WebApplicationFactory 集成测试引用。</summary>
public partial class Program { }
