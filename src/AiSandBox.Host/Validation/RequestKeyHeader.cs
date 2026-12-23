using AiSandBox.Simulation.Contracts;
using FluentValidation;
using FluentValidation.Results;

namespace AiSandBox.Host.Validation;

/// <summary>
/// The key that tells a repeated start of a series from a new one. The keys that Simulation makes itself have a character
/// that is refused here, so the two never meet.
/// </summary>
internal static class RequestKeyHeader
{
    public const string Name = "Idempotency-Key";

    /// <summary>The name in the answer, in the form of the other fields.</summary>
    private const string Field = "IdempotencyKey";

    /// <summary>Null when the request has no such header.</summary>
    /// <exception cref="ValidationException">The header is there more than once, or its value is not valid.</exception>
    public static string? Read(IHeaderDictionary headers)
    {
        if (!headers.TryGetValue(Name, out var values))
        {
            return null;
        }

        return values is [{ } key] && IsValid(key)
            ? key
            : throw new ValidationException(
            [
                new ValidationFailure(
                    Field,
                    $"The header {Name} must be given once, with {SeriesLimits.MinRequestKeyLength} to "
                    + $"{SeriesLimits.MaxRequestKeyLength} letters, digits and hyphens."),
            ]);
    }

    private static bool IsValid(string key) =>
        key.Length is >= SeriesLimits.MinRequestKeyLength and <= SeriesLimits.MaxRequestKeyLength
        && key.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
}
