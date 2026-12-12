namespace SolarTrack.Api.Infrastructure;

/// <summary>Turns exceptions into the one API error shape. Unexpected errors never leak details.</summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiException ex)
        {
            await ErrorWriter.WriteAsync(context, ex.Status, ex.Code, ex.Message, ex.FieldErrors, ex.Details);
        }
        catch (Exception ex) when (ex is InvalidDataException ||
                                   (ex is BadHttpRequestException bad && bad.StatusCode == 413))
        {
            // Request body or one multipart section larger than the configured limit.
            await ErrorWriter.WriteAsync(context, 413, "PAYLOAD_TOO_LARGE",
                "The upload is too large. Photos and signatures must be 10 MB or smaller.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            await ErrorWriter.WriteAsync(context, 500, "INTERNAL_ERROR",
                "Something went wrong on the server. Please try again.");
        }
    }
}
