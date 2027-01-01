using System.Text.Json;
using AiSandBox.Host.Validation;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.ErrorHandling;

/// <summary>The one shape of an answer to a request with values that cannot be read or are not valid.</summary>
internal static class InvalidRequest
{
    private const string JsonRoot = "$";

    /// <summary>MVC gives no message of its own for a body, because those of the JSON reader are switched off.</summary>
    private const string Unreadable = "The value cannot be read.";

    /// <summary>A body, id or query value that cannot be read, found by MVC before the action runs.</summary>
    public static IActionResult ToResponse(ActionContext context) => new ProblemActionResult(ToProblem(
        context.ModelState.SelectMany(
            entry => entry.Value?.Errors ?? [],
            (entry, error) => (entry.Key, error.ErrorMessage is "" ? Unreadable : error.ErrorMessage)),
        ErrorCodes.ValidationFailed));

    /// <summary>A value that a validator has rejected.</summary>
    public static ValidationProblem ToProblem(ValidationException exception) => ToProblem(
        exception.Errors.Select(error => (error.PropertyName, error.ErrorMessage)), ErrorCodes.ValidationFailed);

    /// <summary>
    /// A value that Simulation has rejected, for example a map without a path. Its text is written for the user: it names
    /// only the setting, its value and what is wrong with it.
    /// </summary>
    public static ValidationProblem ToProblem(InvalidEpisodeSetupException exception) =>
        ToProblem([(exception.Setting, exception.Message)], exception.Code);

    /// <summary>The same for an experiment: every error names its variants, in the fields of the request of an experiment.</summary>
    public static ValidationProblem ToProblem(InvalidExperimentException exception) =>
        ToProblem(ExperimentErrors.Get(exception), exception.Code);

    private static ValidationProblem ToProblem(IEnumerable<(string Path, string Message)> errors, string code) =>
        TypedResults.ValidationProblem(
            errors
                .GroupBy(error => ToFieldName(error.Path), error => error.Message)
                .ToDictionary(field => field.Key, field => field.ToArray()),
            extensions: new Dictionary<string, object?> { ["code"] = code });

    /// <summary>
    /// The path in JSON. MVC gives the path of a value of the body (<c>$.map.width</c>), the validators the names of the
    /// properties (<c>Map.Width</c>). The name is empty when the body as a whole cannot be read.
    /// </summary>
    private static string ToFieldName(string path)
    {
        var name = path.StartsWith(JsonRoot, StringComparison.Ordinal) ? path[JsonRoot.Length..].TrimStart('.') : path;
        return string.Join('.', name.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }

    /// <summary>MVC wants an action result here; its own for a problem could choose another content type.</summary>
    private sealed class ProblemActionResult(ValidationProblem problem) : ActionResult
    {
        public override Task ExecuteResultAsync(ActionContext context) => problem.ExecuteAsync(context.HttpContext);
    }
}
