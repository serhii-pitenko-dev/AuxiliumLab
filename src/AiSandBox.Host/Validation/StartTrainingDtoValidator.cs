using AiSandBox.Api.Dtos;
using AiSandBox.Host.Trainings;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>
/// The rules of the settings, also those between two of them: here a request gets all its errors at once, in Simulation the first
/// one. Names the same field as Simulation does. Only the room for the enemies is checked there alone: a repeated start gets its
/// training also when the same settings would be refused now.
/// </summary>
internal sealed class StartTrainingDtoValidator : AbstractValidator<StartTrainingDto>
{
    private const string NoMeaning = "Has no meaning in this training and must be omitted.";

    private static readonly TrainingSettings Defaults = new();

    // The rules accept null: an omitted setting gets its default.
    public StartTrainingDtoValidator()
    {
        RuleFor(dto => dto.Name).MustBeAName(TrainingLimits.MinNameLength, TrainingLimits.MaxNameLength);
        RuleFor(dto => dto.Learns).MustBeAMode();
        RuleFor(dto => dto.LearningsPerPhase)
            .InclusiveBetween(TrainingLimits.MinLearningsPerPhase, TrainingLimits.MaxLearningsPerPhase);
        RuleFor(dto => dto.BlockSharePercent)
            .InclusiveBetween(EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent);
        RuleFor(dto => dto.ActorSpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.VisionRadius)
            .InclusiveBetween(EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius)
            .When(dto => !Learns(dto, ActorSide.Hero));
        RuleFor(dto => dto.VisionRadius)
            .InclusiveBetween(TrainingLimits.MinVisionRadius, TrainingLimits.MaxVisionRadius)
            .When(dto => Learns(dto, ActorSide.Hero));
        RuleFor(dto => dto.Brain).MustBeABrainOf(ActorSide.Hero);
        this.ModelMustFit(dto => dto.ModelId, dto => dto.Brain);

        // Its radius is the one of an opponent.
        RuleFor(dto => dto.Enemies!).SetValidator(new EnemySettingsDtoValidator());
        RuleFor(dto => dto.Enemies!.VisionRadius)
            .InclusiveBetween(TrainingLimits.MinVisionRadius, TrainingLimits.MaxVisionRadius)
            .When(dto => dto.Enemies?.VisionRadius is >= EpisodeLimits.MinVisionRadius and <= EpisodeLimits.MaxVisionRadius
                && Learns(dto, ActorSide.Enemy));

        RuleFor(dto => dto.ExitReward).MustBeAReward(TrainingLimits.MinExitReward, TrainingLimits.MaxExitReward);
        RuleFor(dto => dto.CaughtPenalty).MustBeAReward(TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty);
        RuleFor(dto => dto.Penalty).MustBeAReward(TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty);
        RuleFor(dto => dto.WallPenalty).MustBeAWallPenalty();
        RuleFor(dto => dto.EnemyRewards!).SetValidator(new EnemyRewardsDtoValidator());
        RuleFor(dto => dto.ThresholdPercent)
            .InclusiveBetween(TrainingLimits.MinThresholdPercent, TrainingLimits.MaxThresholdPercent);
        RuleFor(dto => dto).Custom(CheckMode);

        // The number of stages is checked first, so a long list is one error.
        RuleFor(dto => dto.Stages)
            .Must(HasValidCount)
            .WithMessage($"Must have {TrainingLimits.MinStages} to {TrainingLimits.MaxStages} stages.");
        When(dto => HasValidCount(dto.Stages), () =>
        {
            // The validator of a stage passes over null. With Cascade Stop only the first wrong stage would be named.
            RuleForEach(dto => dto.Stages).NotNull().SetValidator(new StageDtoValidator()!);
            RuleFor(dto => dto).Custom(CheckStages);
        });
    }

    private static bool HasValidCount(IReadOnlyList<StartTrainingStageDto?>? stages) =>
        stages is null or { Count: >= TrainingLimits.MinStages and <= TrainingLimits.MaxStages };

    /// <summary>Null when it is not valid by itself, so it has an error of its own.</summary>
    private static EnemyAmount? FindAmount(StartTrainingDto dto) =>
        EnemyAmountRules.Find(dto.Enemies?.Way, dto.Enemies?.Count, dto.Enemies?.Value);

    private static string GetPathOfAmount(EnemyAmount amount) => GetPathOfEnemies(
        amount.Way == EnemyWay.FixedNumber ? nameof(EnemySettingsDto.Count) : nameof(EnemySettingsDto.Value));

    /// <summary>False also when the mode is not valid.</summary>
    private static bool Learns(StartTrainingDto dto, ActorSide side) =>
        TrainingRules.TryGetMode(dto.Learns, out var mode) && mode.Learns(side);

    /// <summary>The number of enemies that the mode needs, and the settings that have no meaning in it.</summary>
    private static void CheckMode(StartTrainingDto dto, ValidationContext<StartTrainingDto> context)
    {
        if (!TrainingRules.TryGetMode(dto.Learns, out var mode))
        {
            return;
        }

        var amount = FindAmount(dto);
        if (amount is not null && TrainingRules.GetErrorOfAmount(mode, amount) is { } wrongAmount)
        {
            context.AddFailure(GetPathOfAmount(amount), wrongAmount);
        }

        // With a wrong number of enemies the other errors are those of a right one: with enemies, unless there are clearly none.
        var hasEnemies = mode.NeedsEnemies()
            || (amount is null ? dto.Enemies?.Count is not < 0 && dto.Enemies?.Value is not < 0 : amount.Value > 0);
        var defaults = TrainingSettings.GetDefaults(mode, hasEnemies);
        Check(nameof(dto.LearningsPerPhase), dto.LearningsPerPhase, defaults.LearningsPerPhase);
        Check(nameof(dto.Brain), dto.Brain, defaults.ActorBrain);
        Check(nameof(dto.ModelId), GetModel(dto.Brain, dto.ModelId), defaults.ActorBrain);
        if (defaults.HasEnemies)
        {
            // Without enemies their brain has no effect, but is no error, as in the other settings of episodes.
            Check(GetPathOfEnemies(nameof(EnemySettingsDto.Brain)), dto.Enemies?.Brain, defaults.Enemies.Brain);
            Check(
                GetPathOfEnemies(nameof(EnemySettingsDto.ModelId)),
                GetModel(dto.Enemies?.Brain, dto.Enemies?.ModelId),
                defaults.Enemies.Brain);
        }

        Check(nameof(dto.ExitReward), dto.ExitReward, defaults.ExitReward);
        Check(nameof(dto.CaughtPenalty), dto.CaughtPenalty, defaults.CaughtPenalty);
        Check(nameof(dto.Penalty), dto.Penalty, defaults.Penalty);
        Check(nameof(dto.WallPenalty), dto.WallPenalty, defaults.WallPenalty);
        Check(nameof(dto.EnemyRewards), dto.EnemyRewards, defaults.EnemyRewards);
        Check(nameof(dto.ThresholdPercent), dto.ThresholdPercent, defaults.ThresholdPercent);

        // A model without its brain already has an error.
        static long? GetModel(string? brain, long? modelId) => BrainRules.IsTrainedModel(brain) ? modelId : null;

        void Check(string field, object? given, object? meaning)
        {
            if (given is not null && meaning is null)
            {
                context.AddFailure(field, NoMeaning);
            }
        }
    }

    /// <summary>
    /// What the stages have to do with the other settings. Only of values within their own limits; what Host fills in always
    /// fits, except a proposal for a distance that the default map is too narrow for.
    /// </summary>
    private static void CheckStages(StartTrainingDto dto, ValidationContext<StartTrainingDto> context)
    {
        if (!TrainingRules.TryGetMode(dto.Learns, out var mode) || FindAmount(dto) is not { } amount)
        {
            return;
        }

        var hasEnemies = amount.Value > 0;
        var distance = dto.Enemies?.Distance ?? Defaults.Enemies.Distance;
        if (dto.Stages is not { } stages)
        {
            if (hasEnemies
                && distance <= EpisodeLimits.MaxEnemyDistance
                && TrainingRules.GetErrorOfDistance(distance, TrainingLimits.DefaultWidth) is { } wrongForProposal)
            {
                context.AddFailure(GetPathOfEnemies(nameof(EnemySettingsDto.Distance)), wrongForProposal);
            }

            return;
        }

        for (var index = 0; index < stages.Count; index++)
        {
            if (stages[index] is { } stage)
            {
                CheckMark(stage, index);
                CheckLength(stage, GetPathOfStage(index, nameof(stage.MaxTurns)));
            }
        }

        // A mark that is wrong by itself has its own error.
        if (hasEnemies && !mode.NeedsEnemies() && stages.All(stage => stage?.WithEnemies is false))
        {
            context.AddFailure(nameof(dto.Stages), "Must have at least one stage with enemies.");
        }

        CheckDistance(stages);

        bool HasEnemies(StartTrainingStageDto stage) => hasEnemies && stage.WithEnemies is not false;

        void CheckMark(StartTrainingStageDto stage, int index)
        {
            var field = GetPathOfStage(index, nameof(stage.WithEnemies));
            if (stage.WithEnemies is true && !hasEnemies)
            {
                context.AddFailure(field, "Must be omitted or false: the training has no enemies.");
            }
            else if (stage.WithEnemies is false && mode.NeedsEnemies())
            {
                context.AddFailure(field, $"Must be omitted or true when {mode} learns.");
            }
            else if (!HasEnemies(stage) && IsEnemyCount(stage.EnemyCount))
            {
                context.AddFailure(
                    GetPathOfStage(index, nameof(stage.EnemyCount)), "Must be omitted in a stage without enemies.");
            }
        }

        void CheckLength(StartTrainingStageDto stage, string field)
        {
            var settings = Defaults with
            {
                ActorSpeed = dto.ActorSpeed ?? Defaults.ActorSpeed,
                Enemies = Defaults.Enemies with { Amount = amount, Speed = dto.Enemies?.Speed ?? Defaults.Enemies.Speed },
            };
            if (!IsSpeed(settings.ActorSpeed)
                || !IsSpeed(settings.Enemies.Speed)
                || stage.MaxTurns is not ({ } turns and >= TrainingLimits.MinTurns and <= TrainingLimits.MaxTurns))
            {
                return;
            }

            var steps = turns * mode.GetSides().Max(settings.GetSpeed);
            if (steps > TrainingLimits.MaxEpisodeSteps)
            {
                context.AddFailure(
                    field, $"Turns x speed must be at most {TrainingLimits.MaxEpisodeSteps}, but is {steps}.");
                return;
            }

            // Without a valid size only a given and a fixed number are known.
            var isSize = TrainingRules.IsSize(stage.Width, stage.Height);
            if (stage.EnemyCount is not null ? !IsEnemyCount(stage.EnemyCount) : !isSize && amount.Way != EnemyWay.FixedNumber)
            {
                return;
            }

            // Too many enemies are the error of Simulation, and not a second one of the turns here.
            var (width, height) = isSize ? (stage.Width!.Value, stage.Height!.Value) : default;
            var blockShare = dto.BlockSharePercent ?? Defaults.BlockSharePercent;
            var most = isSize && TrainingRules.IsRoomKnown(distance, blockShare)
                ? EnemyAmount.GetLimit(width, height, distance, blockShare)
                : EpisodeLimits.MaxEnemies;
            var allSteps = turns * settings.GetStepsPerTurn(width, height, HasEnemies(stage), stage.EnemyCount);
            if (allSteps > EpisodeLimits.MaxEpisodeSteps
                && settings.GetEnemyCount(width, height, HasEnemies(stage), stage.EnemyCount) <= most)
            {
                context.AddFailure(
                    field, $"The steps of all actors must be at most {EpisodeLimits.MaxEpisodeSteps}, but are {allSteps}.");
            }
        }

        // The error names the narrowest stage: a distance that is possible there is possible in every stage.
        void CheckDistance(IReadOnlyList<StartTrainingStageDto?> all)
        {
            var narrowest = Enumerable.Range(0, all.Count)
                .Where(index => all[index] is { Width: >= TrainingLimits.MinWidth } stage && HasEnemies(stage))
                .OrderBy(index => all[index]!.Width)
                .Take(1);
            foreach (var index in narrowest)
            {
                var width = all[index]!.Width;
                if (distance >= width && distance <= EpisodeLimits.MaxEnemyDistance)
                {
                    context.AddFailure(
                        GetPathOfEnemies(nameof(EnemySettingsDto.Distance)),
                        $"Is {distance}, but must be smaller than the width of every stage with enemies, and stage {index + 1} "
                        + $"has {width}: set a smaller distance, a wider stage, or a stage without enemies.");
                }
            }
        }
    }

    private static bool IsEnemyCount(int? value) =>
        value is >= TrainingLimits.MinEnemyCount and <= TrainingLimits.MaxEnemyCount;

    private static bool IsSpeed(int value) => value is >= EpisodeLimits.MinActorSpeed and <= EpisodeLimits.MaxActorSpeed;

    private static string GetPathOfEnemies(string field) => $"{nameof(StartTrainingDto.Enemies)}.{field}";

    private static string GetPathOfStage(int index, string field) => $"{nameof(StartTrainingDto.Stages)}[{index}].{field}";

    private sealed class StageDtoValidator : AbstractValidator<StartTrainingStageDto>
    {
        public StageDtoValidator()
        {
            RuleFor(dto => dto.Width).NotNull().InclusiveBetween(TrainingLimits.MinWidth, TrainingLimits.MaxWidth);
            RuleFor(dto => dto.Height).NotNull().InclusiveBetween(TrainingLimits.MinHeight, TrainingLimits.MaxHeight);
            RuleFor(dto => dto.Episodes).InclusiveBetween(TrainingLimits.MinEpisodes, TrainingLimits.MaxEpisodes);
            RuleFor(dto => dto.MaxTurns).InclusiveBetween(TrainingLimits.MinTurns, TrainingLimits.MaxTurns);
            RuleFor(dto => dto.EnemyCount).InclusiveBetween(TrainingLimits.MinEnemyCount, TrainingLimits.MaxEnemyCount);
        }
    }

    private sealed class EnemyRewardsDtoValidator : AbstractValidator<EnemyRewardsDto>
    {
        public EnemyRewardsDtoValidator()
        {
            RuleFor(dto => dto.CatchReward).MustBeAReward(TrainingLimits.MinExitReward, TrainingLimits.MaxExitReward);
            RuleFor(dto => dto.CatchBonus).MustBeAReward(TrainingLimits.MinCatchBonus, TrainingLimits.MaxCatchBonus);
            RuleFor(dto => dto.ExitPenalty).MustBeAReward(TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty);
            RuleFor(dto => dto.Penalty).MustBeAReward(TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty);
            RuleFor(dto => dto.WallPenalty).MustBeAWallPenalty();
        }
    }
}
