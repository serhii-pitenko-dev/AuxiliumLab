using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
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
        this.AmountMustFit(dto => dto.EnemyWay, dto => dto.EnemyCount, dto => dto.EnemyValue);
        RuleFor(dto => dto.EnemySpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.EnemyDistance).InclusiveBetween(EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance);
        RuleFor(dto => dto).Custom(CheckTogether);
    }

    private static void CheckTogether(ProposedStagesQueryDto dto, ValidationContext<ProposedStagesQueryDto> context)
    {
        // A value that is wrong by itself has an error of its own.
        if (EnemyAmountRules.Find(dto.EnemyWay, dto.EnemyCount, dto.EnemyValue) is not { } amount)
        {
            return;
        }

        var field = amount.Way == EnemyWay.FixedNumber ? nameof(dto.EnemyCount) : nameof(dto.EnemyValue);
        if (TrainingRules.TryGetMode(dto.Learns, out var mode) && TrainingRules.GetErrorOfAmount(mode, amount) is { } wrongAmount)
        {
            context.AddFailure(field, wrongAmount);
        }

        // The map itself is the last and largest stage.
        if (TrainingRules.IsSize(dto.Width, dto.Height)
            && EnemyAmountRules.GetErrorOfNumber(amount, dto.Width!.Value, dto.Height!.Value, "the map") is { } wrongNumber)
        {
            context.AddFailure(field, wrongNumber);
        }

        // As above for the width.
        if (amount.Value > 0
            && dto.Width is { } width and >= TrainingLimits.MinWidth
            && TrainingRules.GetErrorOfDistance(dto.EnemyDistance ?? Defaults.Distance, width) is { } wrongDistance)
        {
            context.AddFailure(nameof(dto.EnemyDistance), wrongDistance);
        }
    }
}
