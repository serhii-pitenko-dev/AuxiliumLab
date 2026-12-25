using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal static class BrainRules
{
    /// <summary>Accepts null: an omitted brain gets its default.</summary>
    public static void MustBeABrainOf<T>(this IRuleBuilderInitial<T, string?> rule, ActorSide side) => rule
        .Cascade(CascadeMode.Stop)
        .IsEnumName(typeof(BrainKind), caseSensitive: false)
        .Must(brain => brain is null || SideBrains.Get(side).Contains(Enum.Parse<BrainKind>(brain, ignoreCase: true)))
        .WithMessage($"Must be one of: {string.Join(", ", SideBrains.Get(side))}.");
}
