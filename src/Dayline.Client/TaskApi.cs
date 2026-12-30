using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dayline.Client;

// The host supplies the authenticated HttpClient. Only relative Dayline routes are used.
public sealed class TaskApi(HttpClient http)
{
    public async Task<T> Read<T>(string path) => await Send<T>(HttpMethod.Get, path);

    public async Task<T> Send<T>(HttpMethod method, string path, object? body = null, long? version = null, string? requestKey = null)
    {
        using var request = new HttpRequestMessage(method, "/api/v1/" + path);
        if (requestKey != null) request.Headers.Add("Idempotency-Key", requestKey);
        if (body != null) request.Content = JsonContent.Create(body);
        if (version.HasValue) request.Headers.IfMatch.ParseAdd($"\"{version}\"");
        using var response = await http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var message = $"请求失败 ({(int)response.StatusCode})";
            try
            {
                var error = await response.Content.ReadFromJsonAsync<JsonElement>();
                if (error.TryGetProperty("message", out var text)) message = text.GetString() ?? message;
            }
            catch (JsonException) { }
            if (response.StatusCode == System.Net.HttpStatusCode.PreconditionFailed)
                message = "内容已被修改。请关闭编辑窗口并刷新后重试。";
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent) return default!;
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}

public record TaskPage<T>(T[] Items);
public record TaskTarget(Guid? Id, string Title, Guid? ProjectId, Guid? AreaId);
public record Targets(TaskTarget[] Projects, TaskTarget[] Headings);
public record TagRow(Guid Id, string Name, long Version);
public record TaskRow(Guid Id, string Title, string? Note, DateOnly? PlannedDate, DateOnly? DueDate,
    bool IsSomeday, DateTime? CompletedAt, Guid? ProjectId, Guid? HeadingId, Guid[] Tags,
    CheckRow[] Checklist, bool HasRecurrence, long Version,
    TimeOnly? StartTime = null, TimeOnly? DueTime = null, bool IsAllDay = false, Guid? CategoryId = null)
{
    public bool IsOverdue(DateTime now) => CompletedAt == null && DueDate is DateOnly date &&
        date.ToDateTime(DueTime ?? TimeOnly.MaxValue) < now;

    public string When
    {
        get
        {
            string Stamp(DateOnly? day, TimeOnly? time) => day?.ToString("M月d日") +
                (time == null ? "" : " " + time.Value.ToString("HH:mm"));
            var start = Stamp(PlannedDate, StartTime);
            var end = Stamp(DueDate, DueTime);
            var range = PlannedDate == null ? (DueDate == null ? "" : "截止 " + end) :
                DueDate == null ? "开始 " + start : start == end ? start : start + " – " + end;
            return (IsAllDay ? "全天 " : "") + range;
        }
    }

    public string Summary => $"{(CompletedAt == null ? "○" : "✓")}  {Title}";
    public string Info => $"{When} {(HasRecurrence ? "重复 " : "")}{(Checklist.Length > 0 ? $"清单 {Checklist.Count(x => x.IsChecked)}/{Checklist.Length}" : "")} {(string.IsNullOrWhiteSpace(Note) ? "" : "备注")}";
}
public class CheckRow
{
    public Guid? Id { get; set; }
    public string Content { get; set; } = "";
    public bool IsChecked { get; set; }
}
public record RuleData(string Frequency, int IntervalCount, DateOnly StartDate, DateOnly? EndDate, bool Active, long Version);
public record RuleResponse(RuleData? Rule);
public record ProjectLabels(Guid[] TagIds, long Version);
public record SharedRow(Guid Id, string Title, DateTime StartAt, DateTime EndAt, string Status, long Version);

public record AreaRow(Guid? Id, string Name, int SortOrder, long Version);
public record ProjectIndex(AreaRow[] Areas, ProjectSummary[] Projects);
public record ProjectSummary(Guid Id, string Title, Guid? AreaId, string Status, DateTime? ClosedAt)
{
    public string Label => Status == "ACTIVE" ? Title :
        $"{(Status == "COMPLETED" ? "已完成" : "已归档")} · {Title}  {ClosedAt:yyyy-MM-dd}";
}
public record ProjectRow(Guid Id, string Title, string? Goal, Guid? AreaId, string Status, long Version);
public record HeadingRow(Guid Id, string Title, int SortOrder, bool Archived, long Version)
{
    public string Label => Archived ? $"{Title}（已归档）" : Title;
}
public record ProjectTask(Guid Id, string Title, Guid? HeadingId, DateTime? CompletedAt);
public record ProjectDetail(ProjectRow Project, HeadingRow[] Headings, ProjectTask[] Tasks,
    int Total, int Completed, double? Progress);


public record SearchHit(string Type, Guid Id, string Title, string Subtitle, Guid? ProjectId);
public record SearchResponse(string Kind, string? TargetView, string? AnchorDate, SearchHit[]? Items);


public record DateCandidateRow(string Date, string Label);
public record DateParseResponse(string Status, string? ResolvedDate, DateCandidateRow[] Candidates, string DisplayText, string Message);
