using System.Linq.Expressions;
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

    public static bool IsTrainedModel(string? brain) =>
        string.Equals(brain, nameof(BrainKind.TrainedModel), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A model exactly with its brain. Whether there is such a model of this side, and whether the radius is its own, is a question
    /// for Simulation.
    /// </summary>
    public static void ModelMustFit<T>(
        this AbstractValidator<T> validator, Expression<Func<T, long?>> modelId, Func<T, string?> brain)
    {
        validator.RuleFor(modelId)
            .NotNull()
            .When(dto => IsTrainedModel(brain(dto)))
            .WithMessage($"Must be given with the brain {nameof(BrainKind.TrainedModel)}.");
        validator.RuleFor(modelId)
            .Null()
            .When(dto => !IsTrainedModel(brain(dto)))
            .WithMessage($"Must be omitted without the brain {nameof(BrainKind.TrainedModel)}.");
    }
}
