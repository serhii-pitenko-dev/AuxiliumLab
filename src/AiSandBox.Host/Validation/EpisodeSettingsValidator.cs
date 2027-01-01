using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>
/// The rules that all requests with episode settings have in common. Whether the map has room for the enemies is a question for
/// Simulation: a repeated start gets its series also when the same settings would be refused now.
/// </summary>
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
        RuleFor(dto => dto.Brain).MustBeABrainOf(ActorSide.Hero);
        RuleFor(dto => dto.Enemies!).SetValidator(new EnemySettingsDtoValidator());
        this.ModelMustFit(dto => dto.ModelId, dto => dto.Brain);
    }
}
