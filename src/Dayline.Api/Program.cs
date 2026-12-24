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

app.MapPersonalSchedules();

// ---------- 共享项目日程（UC34–UC39） ----------
app.MapSharedSchedules();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>供 WebApplicationFactory 集成测试引用。</summary>
public partial class Program { }
