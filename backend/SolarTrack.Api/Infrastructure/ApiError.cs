using System.Text.Json;

namespace SolarTrack.Api.Infrastructure;

/// <summary>One invalid field, reported against the right form field in Angular.</summary>
public record FieldError(string Field, string Message);

/// <summary>The one error shape used by the whole API.</summary>
public record ApiErrorResponse(
    int Status,
    string Code,
    string Message,
    IReadOnlyList<FieldError> FieldErrors,
    string CorrelationId,
    object? Details = null);

/// <summary>Throw this from a service to return a clean error to the client.</summary>
public class ApiException : Exception
{
    public int Status { get; }
    public string Code { get; }
    public IReadOnlyList<FieldError> FieldErrors { get; }
    /// <summary>Extra data for the client, for example the jobs that block deactivating a user.</summary>
    public object? Details { get; }

    public ApiException(int status, string code, string message, IReadOnlyList<FieldError>? fieldErrors = null,
        object? details = null)
        : base(message)
    {
        Status = status;
        Code = code;
        FieldErrors = fieldErrors ?? Array.Empty<FieldError>();
        Details = details;
    }

    /// <summary>A 400 that points at one form field.</summary>
    public static ApiException Field(string field, string message) =>
        new(400, "VALIDATION_FAILED", "Some fields are invalid.", new[] { new FieldError(field, message) });
}

public static class Naming
{
    public static string ToCamel(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
}

public static class ErrorWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string CorrelationIdOf(HttpContext context) =>
        context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier;

    public static async Task WriteAsync(
        HttpContext context, int status, string code, string message,
        IReadOnlyList<FieldError>? fieldErrors = null, object? details = null)
    {
        if (context.Response.HasStarted) return;

        var body = new ApiErrorResponse(status, code, message,
            fieldErrors ?? Array.Empty<FieldError>(), CorrelationIdOf(context), details);

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
    }
}
