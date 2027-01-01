using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>The limits hold also with 0 enemies. The room for the enemies and the sum of the steps of all
/// actors are questions for Simulation.</summary>
internal sealed class EnemySettingsDtoValidator : AbstractValidator<EnemySettingsDto>
{
    // The rules accept null: an omitted setting gets its default.
    public EnemySettingsDtoValidator()
    {
        this.AmountMustFit(dto => dto.Way, dto => dto.Count, dto => dto.Value);
        RuleFor(dto => dto.Distance).InclusiveBetween(EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance);
        RuleFor(dto => dto.Speed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.VisionRadius).InclusiveBetween(EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius);
        RuleFor(dto => dto.Brain).MustBeABrainOf(ActorSide.Enemy);
        this.ModelMustFit(dto => dto.ModelId, dto => dto.Brain);
    }
}
