using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class ProposedStagesQueryDtoValidator : AbstractValidator<ProposedStagesQueryDto>
{
    private static readonly TrainingSettings Defaults = new();

    // Except for the first three the rules accept null: an omitted setting gets its default.
    public ProposedStagesQueryDtoValidator()
    {
        RuleFor(dto => dto.Width).NotNull().InclusiveBetween(ProposedStages.MinWidth, TrainingLimits.MaxWidth);
        RuleFor(dto => dto.Height).NotNull().InclusiveBetween(ProposedStages.MinHeight, TrainingLimits.MaxHeight);
        RuleFor(dto => dto.ActorSpeed)
            .NotNull()
            .InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.Learns).MustBeAMode();
        this.AmountMustFit(dto => dto.EnemyWay, dto => dto.EnemyCount, dto => dto.EnemyValue);
        RuleFor(dto => dto.EnemySpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.EnemyDistance).InclusiveBetween(EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance);
        RuleFor(dto => dto.BlockSharePercent)
            .InclusiveBetween(EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent);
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
        var distance = dto.EnemyDistance ?? Defaults.Enemies.Distance;
        if (amount.Value == 0 || dto.Width is not ({ } width and >= ProposedStages.MinWidth))
        {
            return;
        }

        if (TrainingRules.GetErrorOfDistance(distance, width) is { } wrongDistance)
        {
            context.AddFailure(nameof(dto.EnemyDistance), wrongDistance);
        }
        else if (FindErrorOfNumber(amount, dto, distance) is { } wrongNumber)
        {
            context.AddFailure(field, wrongNumber);
        }
    }

    /// <summary>
    /// The one check of the number in Host: a proposal has no request key and is no new work, and its fields have names of their own.
    /// </summary>
    private static string? FindErrorOfNumber(EnemyAmount amount, ProposedStagesQueryDto dto, int distance)
    {
        var blockShare = dto.BlockSharePercent ?? Defaults.BlockSharePercent;
        if (!TrainingRules.IsSize(dto.Width, dto.Height) || !TrainingRules.IsRoomKnown(distance, blockShare))
        {
            return null;
        }

        var (width, height) = (dto.Width!.Value, dto.Height!.Value);
        var count = amount.GetCount(width, height);
        var limit = EnemyAmount.GetLimit(width, height, distance, blockShare);
        return count > limit
            ? FormattableString.Invariant($"Gives {count} enemies on the map with {width}x{height}, but at most {limit} are possible. ")
                + FormattableString.Invariant($"The largest value there is {amount.GetLargestValue(width, height, limit):0.##}.")
            : null;
    }
}
