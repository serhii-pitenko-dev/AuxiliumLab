using System.Text.Json;
using AiSandBox.SharedKernel;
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
            (entry, error) => (entry.Key, error.ErrorMessage is "" ? Unreadable : error.ErrorMessage))));

    /// <summary>A value that a validator has rejected.</summary>
    public static ValidationProblem ToProblem(ValidationException exception) =>
        ToProblem(exception.Errors.Select(error => (error.PropertyName, error.ErrorMessage)));

    private static ValidationProblem ToProblem(IEnumerable<(string Path, string Message)> errors) =>
        TypedResults.ValidationProblem(
            errors
                .GroupBy(error => ToFieldName(error.Path), error => error.Message)
                .ToDictionary(field => field.Key, field => field.ToArray()),
            extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.ValidationFailed });

    /// <summary>
    /// The name in JSON. MVC gives the path of a value of the body (<c>$.width</c>), the validators the name of the
    /// property (<c>Width</c>). The name is empty when the body as a whole cannot be read.
    /// </summary>
    private static string ToFieldName(string path)
    {
        var name = path.StartsWith(JsonRoot, StringComparison.Ordinal) ? path[JsonRoot.Length..].TrimStart('.') : path;
        return JsonNamingPolicy.CamelCase.ConvertName(name);
    }

    /// <summary>MVC wants an action result here; its own for a problem could choose another content type.</summary>
    private sealed class ProblemActionResult(ValidationProblem problem) : ActionResult
    {
        public override Task ExecuteResultAsync(ActionContext context) => problem.ExecuteAsync(context.HttpContext);
    }
}
