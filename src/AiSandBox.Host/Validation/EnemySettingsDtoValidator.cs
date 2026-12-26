using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>The limits hold also with 0 enemies. The sum of the steps of all actors is a question for Simulation.</summary>
internal sealed class EnemySettingsDtoValidator : AbstractValidator<EnemySettingsDto>
{
    // The rules accept null: an omitted setting gets its default.
    public EnemySettingsDtoValidator()
    {
        RuleFor(dto => dto.Count).InclusiveBetween(EpisodeLimits.MinEnemies, EpisodeLimits.MaxEnemies);
        RuleFor(dto => dto.Distance).InclusiveBetween(EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance);
        RuleFor(dto => dto.Speed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.VisionRadius).InclusiveBetween(EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius);
        RuleFor(dto => dto.Brain).MustBeABrainOf(ActorSide.Enemy);
        this.ModelMustFit(dto => dto.ModelId, dto => dto.Brain);
    }
}
