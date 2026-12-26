using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal static class BrainRules
{
    /// <summary>What the API offers and accepts. It has no field yet for a model of the enemies.</summary>
    public static IReadOnlyList<BrainKind> GetOffered(ActorSide side) => side == ActorSide.Hero
        ? SideBrains.Get(side)
        : [.. SideBrains.Get(side).Where(brain => brain != BrainKind.TrainedModel)];

    /// <summary>Accepts null: an omitted brain gets its default.</summary>
    public static void MustBeABrainOf<T>(this IRuleBuilderInitial<T, string?> rule, ActorSide side) => rule
        .Cascade(CascadeMode.Stop)
        .IsEnumName(typeof(BrainKind), caseSensitive: false)
        .Must(brain => brain is null || GetOffered(side).Contains(Enum.Parse<BrainKind>(brain, ignoreCase: true)))
        .WithMessage($"Must be one of: {string.Join(", ", GetOffered(side))}.");
}
