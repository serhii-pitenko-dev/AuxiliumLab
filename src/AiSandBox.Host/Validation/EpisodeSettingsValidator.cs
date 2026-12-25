using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>The rules that all requests with episode settings have in common.</summary>
internal abstract class EpisodeSettingsValidator<T> : AbstractValidator<T>
    where T : IEpisodeSettingsDto
{
    // The rules accept null: an omitted setting gets its default.
    protected EpisodeSettingsValidator()
    {
        RuleFor(dto => dto.Width).InclusiveBetween(EpisodeLimits.MinWidth, EpisodeLimits.MaxWidth);
        RuleFor(dto => dto.Height).InclusiveBetween(EpisodeLimits.MinHeight, EpisodeLimits.MaxHeight);
        RuleFor(dto => dto.BlockSharePercent)
            .InclusiveBetween(EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent);
        RuleFor(dto => dto.MaxTurns).InclusiveBetween(EpisodeLimits.MinTurns, EpisodeLimits.MaxTurns);
        RuleFor(dto => dto.ActorSpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.VisionRadius).InclusiveBetween(EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius);
        RuleFor(dto => dto.Brain)
            .Cascade(CascadeMode.Stop)
            .IsEnumName(typeof(BrainKind), caseSensitive: false)
            .Must(brain => brain is null
                || SideBrains.Get(ActorSide.Hero).Contains(Enum.Parse<BrainKind>(brain, ignoreCase: true)))
            .WithMessage($"Must be one of: {string.Join(", ", SideBrains.Get(ActorSide.Hero))}.");

        // Whether there is such a model, and whether the radius is its own, is a question for Simulation.
        RuleFor(dto => dto.ModelId)
            .NotNull()
            .When(HasTrainedModel)
            .WithMessage($"Must be given with the brain {nameof(BrainKind.TrainedModel)}.");
        RuleFor(dto => dto.ModelId)
            .Null()
            .When(dto => !HasTrainedModel(dto))
            .WithMessage($"Must be omitted without the brain {nameof(BrainKind.TrainedModel)}.");
    }

    private static bool HasTrainedModel(T dto) =>
        string.Equals(dto.Brain, nameof(BrainKind.TrainedModel), StringComparison.OrdinalIgnoreCase);
}
