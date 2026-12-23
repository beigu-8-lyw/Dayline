using System.Globalization;
using Dayline.Api;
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
builder.Services.AddScoped<TaskService>();
builder.Services.AddHostedService<RecurrenceWorker>();
builder.Services.AddScoped<PersonalScheduleService>();
builder.Services.AddScoped<ScheduleCategoryService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<SharedScheduleService>();

var app = builder.Build();

app.UseMiddleware<ActorContextMiddleware>();
app.MapTasks();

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
