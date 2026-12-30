using Microsoft.AspNetCore.Http.Features;
using System.Net;
using Dayline.Api;
using Dayline.Api.Common;
using Dayline.Api.Services;
using Dayline.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Local;

/// <summary>Runs personal endpoints in process. Only collaboration routes have a network transport.</summary>
public sealed class LocalWorkspace : HttpMessageHandler
{
    private sealed class BodyFeature : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    private readonly WebApplication app;
    private readonly RequestDelegate dispatch;
    private readonly RecurrenceWorker worker;
    private readonly HttpMessageInvoker? collaboration;
    private readonly Guid owner;
    public string TimeZone { get; set; }

    public LocalWorkspace(string database, Guid owner, string timeZone, HttpMessageHandler? remote = null)
    {
        this.owner = owner;
        TimeZone = timeZone;
        collaboration = remote == null ? null : new HttpMessageInvoker(remote);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        var connection = new SqliteConnectionStringBuilder { DataSource = database, Pooling = false };
        builder.Services.AddDbContext<DaylineDbContext>(o => o.UseSqlite(connection.ToString())
            .AddInterceptors(new TodoCalendar(() => TimeZone)));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<RecurrenceWorker>();
        builder.Services.AddScoped<TaskService>();
        builder.Services.AddScoped<PersonalScheduleService>();
        builder.Services.AddScoped<ScheduleCategoryService>();
        builder.Services.AddScoped<ReminderService>();
        builder.Services.AddScoped<SearchService>();
        builder.Services.AddScoped<DateParseService>();
        builder.Services.AddScoped<SmartViewService>();
        app = builder.Build();
        using var scope = app.Services.CreateScope();
        TodoCalendar.Prepare(scope.ServiceProvider.GetRequiredService<DaylineDbContext>(), timeZone);

        // Build just the request pipeline. No host Start/Run, listener or loopback port.
        app.UseRouting();
        app.MapTasks();
        app.MapPersonalSchedules();
        app.MapSearchAndDates();
        app.MapSmartViews();
        app.UseEndpoints(_ => { });
        dispatch = ((IApplicationBuilder)app).Build();
        worker = app.Services.GetRequiredService<RecurrenceWorker>();
        worker.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = new PathString(request.RequestUri!.AbsolutePath);
        if (path.StartsWithSegments("/api/v1/shared-projects") ||
            path.StartsWithSegments("/api/v1/shared-schedules") ||
            path.StartsWithSegments("/api/v1/invitations") ||
            path.Equals("/api/v1/me/invitations"))
            return collaboration?.SendAsync(request, ct)
                ?? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        // SQLite executes synchronously, so keep query and serialization work off the UI thread.
        return Task.Run(() => DispatchAsync(request, ct), ct);
    }

    private async Task<HttpResponseMessage> DispatchAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, RequestAborted = ct };
        context.SetActor(new ActorContext { UserId = owner, TimeZone = TimeZone, IsAuthenticated = true });
        var input = context.Request;
        input.Method = request.Method.Method;
        input.Path = request.RequestUri!.AbsolutePath;
        input.QueryString = new QueryString(request.RequestUri.Query);
        foreach (var header in request.Headers)
            if (!header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                input.Headers[header.Key] = header.Value.ToArray();
        if (request.Content != null)
        {
            var bytes = await request.Content.ReadAsByteArrayAsync(ct);
            input.ContentType = request.Content.Headers.ContentType?.ToString();
            input.ContentLength = bytes.Length;
            if (bytes.Length > 0) context.Features.Set<IHttpRequestBodyDetectionFeature>(new BodyFeature());
            input.Body = new MemoryStream(bytes);
        }
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        await dispatch(context);
        var response = new HttpResponseMessage((HttpStatusCode)context.Response.StatusCode)
        {
            RequestMessage = request, Content = new ByteArrayContent(buffer.ToArray())
        };
        foreach (var header in context.Response.Headers)
            if (!response.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        return response;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            collaboration?.Dispose();
            worker.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        base.Dispose(disposing);
    }
}
