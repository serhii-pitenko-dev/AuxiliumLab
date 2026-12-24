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
        RuleFor(dto => dto.LargestMap)
            .InclusiveBetween(TrainingLimits.SideStep, TrainingLimits.MaxSide)
            .Must(side => side is null || side % TrainingLimits.SideStep == 0)
            .WithMessage($"Must be a multiple of {TrainingLimits.SideStep}.");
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
            .Must((dto, stages) => stages is null || stages.Count == GetStageCount(dto))
            .WithMessage(dto => $"Must have {GetStageCount(dto)} stages, one for every map up to the largest one.");
        When(dto => dto.Stages?.Count == GetStageCount(dto), () =>
        {
            RuleForEach(dto => dto.Stages).Cascade(CascadeMode.Stop).NotNull().SetValidator(new StageDtoValidator()!);
            RuleFor(dto => dto.Stages).Custom(CheckStagesTogether);
        });
    }

    private static string TooManyDecimals => DecimalRules.GetMessage(TrainingLimits.MaxRewardDecimals);

    private static bool HasFewDecimals(decimal? reward) => DecimalRules.HasAtMost(reward, TrainingLimits.MaxRewardDecimals);

    private static int GetStageCount(StartTrainingDto dto) =>
        (dto.LargestMap ?? Defaults.LargestMap) / TrainingLimits.SideStep;

    /// <summary>The order of the sides, and the length of an episode with the speed of all stages.</summary>
    private static void CheckStagesTogether(
        IReadOnlyList<StartTrainingStageDto?>? stages, ValidationContext<StartTrainingDto> context)
    {
        long speed = context.InstanceToValidate.ActorSpeed ?? Defaults.ActorSpeed;
        for (var index = 0; index < stages!.Count; index++)
        {
            if (stages[index] is not { } stage)
            {
                continue;
            }

            var path = $"{nameof(StartTrainingDto.Stages)}[{index}].";
            var side = (index + 1) * TrainingLimits.SideStep;
            if (stage.Side is not null && stage.Side != side)
            {
                context.AddFailure(path + nameof(stage.Side), $"Must be {side}.");
            }

            var turns = stage.MaxTurns ?? TrainingStageSettings.DefaultTurnsPerSide * side;
            if (turns * speed > TrainingLimits.MaxEpisodeSteps)
            {
                context.AddFailure(
                    path + nameof(stage.MaxTurns),
                    $"Turns x speed must be at most {TrainingLimits.MaxEpisodeSteps}, but is {turns * speed}.");
            }
        }
    }

    private sealed class StageDtoValidator : AbstractValidator<StartTrainingStageDto>
    {
        public StageDtoValidator()
        {
            RuleFor(dto => dto.Side).NotNull();
            RuleFor(dto => dto.Episodes).InclusiveBetween(TrainingLimits.MinEpisodes, TrainingLimits.MaxEpisodes);
            RuleFor(dto => dto.MaxTurns).InclusiveBetween(TrainingLimits.MinTurns, TrainingLimits.MaxTurns);
        }
    }
}
