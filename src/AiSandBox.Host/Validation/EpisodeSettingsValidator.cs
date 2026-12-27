using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>The rules that all requests with episode settings have in common.</summary>
internal abstract class EpisodeSettingsValidator<T> : AbstractValidator<T>
    where T : IEpisodeSettingsDto
{
    private static readonly MapSettings DefaultMap = new();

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
        RuleFor(dto => dto).Custom(CheckNumberOfEnemies);
    }

    /// <summary>Only of values within their own limits.</summary>
    private static void CheckNumberOfEnemies(T dto, ValidationContext<T> context)
    {
        var (width, height) = (dto.Width ?? DefaultMap.Width, dto.Height ?? DefaultMap.Height);
        if (width is >= EpisodeLimits.MinWidth and <= EpisodeLimits.MaxWidth
            && height is >= EpisodeLimits.MinHeight and <= EpisodeLimits.MaxHeight
            && EnemyAmountRules.Find(dto.Enemies?.Way, dto.Enemies?.Count, dto.Enemies?.Value) is { } amount
            && EnemyAmountRules.GetErrorOfNumber(amount, width, height, "a map") is { } wrong)
        {
            context.AddFailure($"{nameof(dto.Enemies)}.{nameof(EnemySettingsDto.Value)}", wrong);
        }
    }
}
