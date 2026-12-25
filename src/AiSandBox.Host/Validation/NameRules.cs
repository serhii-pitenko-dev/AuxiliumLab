using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>The rules of a name that the user gives to something saved. Whether it is free is a question for Simulation.</summary>
internal static class NameRules
{
    /// <summary>Accepts null.</summary>
    public static IRuleBuilderOptions<T, string?> MustBeAName<T>(
        this IRuleBuilder<T, string?> rule, int minLength, int maxLength) =>
        rule.Length(minLength, maxLength)
            .Must(name => name is null or "" || !(char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1])))
            .WithMessage("Must not begin or end with a space.");
}
