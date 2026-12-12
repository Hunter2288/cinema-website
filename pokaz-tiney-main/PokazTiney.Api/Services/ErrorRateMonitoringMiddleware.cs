namespace PokazTiney.Api.Services;

public sealed class ErrorRateMonitoringMiddleware(
    RequestDelegate next,
    ErrorRateMonitor monitor,
    ILogger<ErrorRateMonitoringMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var statusCode = StatusCodes.Status200OK;
        try
        {
            await next(context);
            statusCode = context.Response.StatusCode;
        }
        catch (Exception exception)
        {
            statusCode = StatusCodes.Status500InternalServerError;
            logger.LogError("Unhandled request for {Path} failed with {ErrorType}.",
                context.Request.Path, exception.GetType().Name);
            throw;
        }
        finally
        {
            monitor.Record(statusCode);
            if (statusCode >= StatusCodes.Status500InternalServerError)
                logger.LogError("Request for {Path} completed with HTTP {StatusCode}.", context.Request.Path, statusCode);
        }
    }
}
