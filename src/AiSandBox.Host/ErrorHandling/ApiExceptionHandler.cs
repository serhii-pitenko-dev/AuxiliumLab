using AiSandBox.Host.Trainings;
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
        IResult problem = exception switch
        {
            InvalidEpisodeSetupException invalidSetup => InvalidRequest.ToProblem(invalidSetup),
            InvalidExperimentException invalidExperiment => InvalidRequest.ToProblem(invalidExperiment),
            _ => TypedResults.Problem(statusCode: status, extensions: GetExtensions(exception, code)),
        };
        await problem.ExecuteAsync(httpContext);
        return true;
    }

    private static Dictionary<string, object?> GetExtensions(Exception exception, string code)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        switch (exception)
        {
            // What the user has to end or delete first.
            case ModelInUseException inUse:
                extensions["seriesIds"] = inUse.SeriesIds;
                extensions["presetNames"] = inUse.PresetNames;
                extensions["trainingNames"] = inUse.TrainingNames;
                break;
            case ExperimentInUseException inUse:
                extensions["variants"] = inUse.Variants.Select(variant => variant.ToDto()).ToArray();
                break;
            case ExperimentPartlyDeletedException partly:
                extensions["variants"] = new[] { partly.Left.ToDto() };
                break;

            // It can be a name that the request does not have: one made from it for a variant.
            case ExperimentNameTakenException taken:
                extensions["name"] = taken.Name;
                extensions["isOfTraining"] = taken.IsOfTraining;
                break;
        }

        return extensions;
    }

    private static int GetStatus(string code) => code switch
    {
        ErrorCodes.SeriesNotFound or ErrorCodes.RecordingNotFound or ErrorCodes.RecordingStepNotFound
            or ErrorCodes.LiveRunNotFound or ErrorCodes.StepNotPlayed or ErrorCodes.PresetNotFound
            or ErrorCodes.TrainingNotFound or ErrorCodes.ExperimentNotFound => StatusCodes.Status404NotFound,
        ErrorCodes.SeriesStateConflict or ErrorCodes.LiveRunStateConflict or ErrorCodes.PresetNameTaken
            or ErrorCodes.PresetLimitReached or ErrorCodes.LastPreset or ErrorCodes.TrainingNameTaken
            or ErrorCodes.ModelInUse or ErrorCodes.ModelDeleted or ErrorCodes.ExperimentNameTaken
            or ErrorCodes.ExperimentInUse or ErrorCodes.ExperimentPartlyDeleted => StatusCodes.Status409Conflict,

        // The last two are ends of a series, a live run or a training. As the answer to a request they would be our fault.
        ErrorCodes.RecordingUnreadable or ErrorCodes.TrainerFailed or ErrorCodes.ModelUnreadable =>
            StatusCodes.Status500InternalServerError,
        ErrorCodes.DatabaseNotReady or ErrorCodes.DatabaseLost or ErrorCodes.TrainerNotAvailable =>
            StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };

    [LoggerMessage(LogLevel.Warning, "Request failed with code {Code}")]
    private partial void LogRefusedRequest(Exception exception, string code);

    [LoggerMessage(LogLevel.Error, "Request failed with code {Code}")]
    private partial void LogServerFault(Exception exception, string code);

    [LoggerMessage(LogLevel.Error, "Request failed with an unexpected exception")]
    private partial void LogUnexpectedException(Exception exception);
}
