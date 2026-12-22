using AiSandBox.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace AiSandBox.Host.ErrorHandling;

/// <summary>The single place where a failed request becomes a ProblemDetails response with an error code.</summary>
internal sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is ValidationException validationException)
        {
            await InvalidRequest.ToProblem(validationException).ExecuteAsync(httpContext);
            return true;
        }

        int status;
        string code;
        if (exception is AppException appException)
        {
            code = appException.Code;
            status = GetStatus(code);
            LogAppException(exception, code);
        }
        else
        {
            status = StatusCodes.Status500InternalServerError;
            code = ErrorCodes.Unexpected;
            LogUnexpectedException(exception);
        }

        // Writes application/problem+json whatever the request's Accept header says.
        await TypedResults
            .Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(httpContext);
        return true;
    }

    private static int GetStatus(string code) => code switch
    {
        ErrorCodes.SeriesNotFound => StatusCodes.Status404NotFound,
        ErrorCodes.SeriesStateConflict => StatusCodes.Status409Conflict,
        ErrorCodes.DatabaseNotReady or ErrorCodes.DatabaseLost => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };

    [LoggerMessage(LogLevel.Warning, "Request failed with code {Code}")]
    private partial void LogAppException(Exception exception, string code);

    [LoggerMessage(LogLevel.Error, "Request failed with an unexpected exception")]
    private partial void LogUnexpectedException(Exception exception);
}
