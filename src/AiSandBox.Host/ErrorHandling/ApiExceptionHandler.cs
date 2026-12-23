using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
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
            if (status == StatusCodes.Status500InternalServerError)
            {
                LogServerFault(exception, code);
            }
            else
            {
                LogRefusedRequest(exception, code);
            }
        }
        else if (exception is BadHttpRequestException refused)
        {
            // The server cannot take the request, for example because its body is too large. It knows the status.
            status = refused.StatusCode;
            code = ErrorCodes.ValidationFailed;
            LogRefusedRequest(exception, code);
        }
        else
        {
            status = StatusCodes.Status500InternalServerError;
            code = ErrorCodes.Unexpected;
            LogUnexpectedException(exception);
        }

        // Both write application/problem+json whatever the request's Accept header says.
        IResult problem = exception is InvalidEpisodeSetupException invalidSetup
            ? InvalidRequest.ToProblem(invalidSetup)
            : TypedResults.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
        await problem.ExecuteAsync(httpContext);
        return true;
    }

    private static int GetStatus(string code) => code switch
    {
        ErrorCodes.SeriesNotFound or ErrorCodes.RecordingNotFound or ErrorCodes.RecordingStepNotFound
            or ErrorCodes.LiveRunNotFound or ErrorCodes.StepNotPlayed or ErrorCodes.PresetNotFound =>
            StatusCodes.Status404NotFound,
        ErrorCodes.SeriesStateConflict or ErrorCodes.LiveRunStateConflict or ErrorCodes.PresetNameTaken
            or ErrorCodes.PresetLimitReached or ErrorCodes.LastPreset => StatusCodes.Status409Conflict,
        ErrorCodes.RecordingUnreadable => StatusCodes.Status500InternalServerError,
        ErrorCodes.DatabaseNotReady or ErrorCodes.DatabaseLost => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };

    [LoggerMessage(LogLevel.Warning, "Request failed with code {Code}")]
    private partial void LogRefusedRequest(Exception exception, string code);

    [LoggerMessage(LogLevel.Error, "Request failed with code {Code}")]
    private partial void LogServerFault(Exception exception, string code);

    [LoggerMessage(LogLevel.Error, "Request failed with an unexpected exception")]
    private partial void LogUnexpectedException(Exception exception);
}
