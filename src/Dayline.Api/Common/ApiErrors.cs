namespace Dayline.Api.Common;

/// <summary>统一错误响应体：{code, message, fieldErrors, traceId}（设计 §1.3）。</summary>
public sealed record ErrorBody(string Code, string Message, Dictionary<string, string[]>? FieldErrors, string TraceId);

public static class ApiErrors
{
    public static IResult Validation(string message, string? field = null, string code = "VALIDATION_ERROR")
    {
        var fields = field is null ? null : new Dictionary<string, string[]> { [field] = new[] { message } };
        return Results.Json(new ErrorBody(code, message, fields, Guid.NewGuid().ToString("N")), statusCode: 422);
    }

    public static IResult NotFound(string message = "资源不存在或无权访问。")
        => Results.Json(new ErrorBody("NOT_FOUND", message, null, Guid.NewGuid().ToString("N")), statusCode: 404);

    public static IResult Forbidden(string message = "无权执行此操作。")
        => Results.Json(new ErrorBody("FORBIDDEN", message, null, Guid.NewGuid().ToString("N")), statusCode: 403);

    public static IResult Unauthenticated()
        => Results.Json(new ErrorBody("UNAUTHENTICATED", "未登录或会话失效。", null, Guid.NewGuid().ToString("N")), statusCode: 401);

    public static IResult Conflict(string message, string code = "STATE_CONFLICT")
        => Results.Json(new ErrorBody(code, message, null, Guid.NewGuid().ToString("N")), statusCode: 409);

    public static IResult PreconditionFailed()
        => Results.Json(new ErrorBody("VERSION_CONFLICT", "内容已被他人修改，请重新加载。", null, Guid.NewGuid().ToString("N")), statusCode: 412);
}
