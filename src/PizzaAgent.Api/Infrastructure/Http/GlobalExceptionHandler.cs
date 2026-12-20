using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace PizzaAgent.Api.Infrastructure.Http;

/// <summary>Turns every exception into Problem Details without exposing stack trace, SQL or internal names; the detail stays in the log.</summary>
internal sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemResult result;
        if (exception is BadHttpRequestException badRequest)
        {
            result = new ProblemResult(StatusCodes.Status400BadRequest, ErrorCodes.InvalidParameters, "Invalid request", Describe(badRequest));
        }
        else
        {
            LogUnhandled(logger, exception);
            result = new ProblemResult(StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Internal error", "An unexpected error occurred. Try again later.");
        }

        await result.ExecuteAsync(httpContext);
        return true;
    }

    private static string Describe(BadHttpRequestException exception) =>
        exception.InnerException is JsonException { Path: { Length: > 0 } path }
            ? $"The value at '{path}' is missing or has an invalid format."
            : "The request is missing data or has an invalid format.";

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);
}
