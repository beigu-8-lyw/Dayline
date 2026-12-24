using System.Net.Http;
using Dayline.Api;
using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Domain.Entities;
using Dayline.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Dayline.Demo;

public sealed class DemoHost : IAsyncDisposable
{
    private readonly WebApplication app;
    private readonly Dictionary<Guid, string> tokens = new();
    public Guid Owner { get; } = Guid.NewGuid();
    public Guid Partner { get; } = Guid.NewGuid();
    public Guid Schedule { get; } = Guid.NewGuid();
    public Guid Project { get; } = Guid.NewGuid();
    public Guid ReminderScheduleId { get; } = Guid.NewGuid();

    public DemoHost()
    {
        var builder = WebApplication.CreateBuilder();
        var name = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<DaylineDbContext>(o => o.UseInMemoryDatabase(name)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<TaskService>();
        builder.Services.AddScoped<SharedScheduleService>();
        builder.Services.AddScoped<SharedProjectService>();
        builder.Services.AddScoped<PersonalScheduleService>();
        builder.Services.AddScoped<ScheduleCategoryService>();
        builder.Services.AddScoped<ReminderService>();
        builder.Services.AddHostedService<RecurrenceWorker>();
        app = builder.Build();
        app.UseMiddleware<ActorContextMiddleware>();
        app.MapTasks();
        app.MapSharedSchedules();
        app.MapSharedProjects();
        app.MapPersonalSchedules();
    }

    public async Task Start()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DaylineDbContext>();
        var shared = Guid.NewGuid();
        var now = DateTime.UtcNow;
        foreach (var id in new[] { Owner, Partner })
        {
            var token = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(
                System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            tokens.Add(id, token);
            db.UserSessions.Add(new UserSession
            {
                User = new AppUser { Id = id, DisplayName = id == Owner ? "参与者" : "发布者", TimeZone = "Asia/Shanghai" },
                TokenHash = ActorContextMiddleware.HashToken(token), CreatedAt = now, ExpiresAt = now.AddDays(1)
            });
        }
        db.AddRange(
            new PersonalProject { Id = Project, OwnerId = Owner, Title = "软件工程" },
            new PersonalProject { Id = Guid.NewGuid(), OwnerId = Owner, Title = "读书计划" },
            new ProjectHeading { Id = Guid.NewGuid(), ProjectId = Project, Title = "验收准备" },
            new Tag { OwnerId = Owner, Name = "课程" },
            new TaskItem { OwnerId = Owner, Title = "准备演示材料", CreatedAt = now, UpdatedAt = now },
            new SharedProject { Id = shared, Title = "课程设计", CreatedAt = now },
            new Membership { ProjectId = shared, UserId = Owner, JoinedAt = now },
            new Membership { ProjectId = shared, UserId = Partner, JoinedAt = now },
            new SharedSchedule { Id = Schedule, ProjectId = shared, PublisherId = Partner,
                Scope = Dayline.Domain.Enums.ScheduleScope.ALL_MEMBERS,
                Title = "团队评审", StartAt = now.AddHours(1), EndAt = now.AddHours(2),
                CreatedAt = now, UpdatedAt = now, Version = 1 });
        // UC46 演示：一条已到期的提醒（开始时间在未来 1 小时，提醒时间在过去 1 分钟）
        var remindScheduleId = ReminderScheduleId;
        var remindSchedule = new PersonalSchedule
        {
            Id = remindScheduleId, OwnerId = Owner, Title = "项目评审会",
            StartAt = now.AddHours(1), EndAt = now.AddHours(2),
            CreatedAt = now, UpdatedAt = now, Version = 1
        };
        db.Add(remindSchedule);
        db.Add(new ScheduleReminder
        {
            Id = Guid.NewGuid(), ScheduleId = remindScheduleId,
            RemindAt = now.AddMinutes(-1), ReminderType = "IN_APP",
            Status = Dayline.Domain.Enums.ReminderStatus.PENDING, Version = 1
        });
        await db.SaveChangesAsync();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
    }

    public HttpClient Client(Guid actor)
    {
        var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens[actor]);
        return http;
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
