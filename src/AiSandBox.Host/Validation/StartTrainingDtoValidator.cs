using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>
/// All rules of the settings, also those between two of them: Simulation has them too, but asks the trainer first, and a request
/// that is not valid is 400 also when the trainer is off. Names the same field as Simulation does.
/// </summary>
internal sealed class StartTrainingDtoValidator : AbstractValidator<StartTrainingDto>
{
    private static readonly TrainingSettings Defaults = new();

    // The rules accept null: an omitted setting gets its default.
    public StartTrainingDtoValidator()
    {
        RuleFor(dto => dto.Name).MustBeAName(TrainingLimits.MinNameLength, TrainingLimits.MaxNameLength);
        RuleFor(dto => dto.BlockSharePercent)
            .InclusiveBetween(EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent);
        RuleFor(dto => dto.ActorSpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.VisionRadius).InclusiveBetween(TrainingLimits.MinVisionRadius, TrainingLimits.MaxVisionRadius);
        RuleFor(dto => dto.ExitReward)
            .InclusiveBetween(TrainingLimits.MinExitReward, TrainingLimits.MaxExitReward)
            .Must(HasFewDecimals).WithMessage(TooManyDecimals);
        RuleFor(dto => dto.Penalty)
            .InclusiveBetween(TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty)
            .Must(HasFewDecimals).WithMessage(TooManyDecimals);
        RuleFor(dto => dto.ThresholdPercent)
            .InclusiveBetween(TrainingLimits.MinThresholdPercent, TrainingLimits.MaxThresholdPercent);

        // The number of stages is checked first, so a long list is one error.
        RuleFor(dto => dto.Stages)
            .Must(HasValidCount)
            .WithMessage($"Must have {TrainingLimits.MinStages} to {TrainingLimits.MaxStages} stages.");
        When(dto => HasValidCount(dto.Stages), () =>
        {
            // The validator of a stage passes over null. With Cascade Stop only the first wrong stage would be named.
            RuleForEach(dto => dto.Stages).NotNull().SetValidator(new StageDtoValidator()!);
            RuleFor(dto => dto.Stages).Custom(CheckEpisodeLengths);
        });
    }

    private static string TooManyDecimals => DecimalRules.GetMessage(TrainingLimits.MaxRewardDecimals);

    private static bool HasFewDecimals(decimal? reward) => DecimalRules.HasAtMost(reward, TrainingLimits.MaxRewardDecimals);

    private static bool HasValidCount(IReadOnlyList<StartTrainingStageDto?>? stages) =>
        stages is null or { Count: >= TrainingLimits.MinStages and <= TrainingLimits.MaxStages };

    /// <summary>
    /// The length of an episode with the speed of all stages. Only of values within their own limits; the turns that Host
    /// fills in always fit.
    /// </summary>
    private static void CheckEpisodeLengths(
        IReadOnlyList<StartTrainingStageDto?>? stages, ValidationContext<StartTrainingDto> context)
    {
        var speed = context.InstanceToValidate.ActorSpeed ?? Defaults.ActorSpeed;
        if (stages is null || speed is < EpisodeLimits.MinActorSpeed or > EpisodeLimits.MaxActorSpeed)
        {
            return;
        }

        for (var index = 0; index < stages.Count; index++)
        {
            if (stages[index]?.MaxTurns is { } turns and >= TrainingLimits.MinTurns and <= TrainingLimits.MaxTurns
                && turns * speed > TrainingLimits.MaxEpisodeSteps)
            {
                context.AddFailure(
                    $"{nameof(StartTrainingDto.Stages)}[{index}].{nameof(StartTrainingStageDto.MaxTurns)}",
                    $"Turns x speed must be at most {TrainingLimits.MaxEpisodeSteps}, but is {turns * speed}.");
            }
        }
    }

    private sealed class StageDtoValidator : AbstractValidator<StartTrainingStageDto>
    {
        public StageDtoValidator()
        {
            RuleFor(dto => dto.Width).NotNull().InclusiveBetween(TrainingLimits.MinWidth, TrainingLimits.MaxWidth);
            RuleFor(dto => dto.Height).NotNull().InclusiveBetween(TrainingLimits.MinHeight, TrainingLimits.MaxHeight);
            RuleFor(dto => dto.Episodes).InclusiveBetween(TrainingLimits.MinEpisodes, TrainingLimits.MaxEpisodes);
            RuleFor(dto => dto.MaxTurns).InclusiveBetween(TrainingLimits.MinTurns, TrainingLimits.MaxTurns);
        }
    }
}
