using System.Diagnostics;

namespace SolarTrack.Api.Infrastructure;

/// <summary>Gives every request a correlation id and logs one line per request.</summary>
public class CorrelationIdMiddleware
{
    private const string HeaderName = "X-Correlation-Id";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var id = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64)
        {
            id = Guid.NewGuid().ToString("N");
        }

        context.Items["CorrelationId"] = id;
        context.Response.Headers[HeaderName] = id;

        var timer = Stopwatch.StartNew();
        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            try
            {
                await _next(context);
            }
            finally
            {
                timer.Stop();
                _logger.LogInformation("{Method} {Path} -> {Status} in {Elapsed} ms",
                    context.Request.Method, context.Request.Path,
                    context.Response.StatusCode, timer.ElapsedMilliseconds);
            }
        }
    }
}
