using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class ProposedStagesQueryDtoValidator : AbstractValidator<ProposedStagesQueryDto>
{
    private static readonly TrainingEnemySettings Defaults = new();

    // Except for the first three the rules accept null: an omitted setting gets its default.
    public ProposedStagesQueryDtoValidator()
    {
        RuleFor(dto => dto.Width).NotNull().InclusiveBetween(TrainingLimits.MinWidth, TrainingLimits.MaxWidth);
        RuleFor(dto => dto.Height).NotNull().InclusiveBetween(TrainingLimits.MinHeight, TrainingLimits.MaxHeight);
        RuleFor(dto => dto.ActorSpeed)
            .NotNull()
            .InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.Learns).MustBeAMode();
        RuleFor(dto => dto.EnemyCount).InclusiveBetween(EpisodeLimits.MinEnemies, EpisodeLimits.MaxEnemies);
        RuleFor(dto => dto.EnemySpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.EnemyDistance).InclusiveBetween(EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance);
        RuleFor(dto => dto).Custom(CheckTogether);
    }

    private static void CheckTogether(ProposedStagesQueryDto dto, ValidationContext<ProposedStagesQueryDto> context)
    {
        var count = dto.EnemyCount ?? Defaults.Count;
        if (TrainingRules.TryGetMode(dto.Learns, out var mode) && TrainingRules.GetErrorOfCount(mode, count) is { } wrongCount)
        {
            context.AddFailure(nameof(dto.EnemyCount), wrongCount);
        }

        // A width outside its limits has an error of its own.
        if (count > 0
            && dto.Width is { } width and >= TrainingLimits.MinWidth
            && TrainingRules.GetErrorOfDistance(dto.EnemyDistance ?? Defaults.Distance, width) is { } wrongDistance)
        {
            context.AddFailure(nameof(dto.EnemyDistance), wrongDistance);
        }
    }
}
