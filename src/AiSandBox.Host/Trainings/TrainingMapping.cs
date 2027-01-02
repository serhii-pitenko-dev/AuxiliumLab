using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Trainings;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class TrainingMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of its mode.</summary>
    /// <param name="dto">The request.</param>
    /// <param name="seed">The given or the random one.</param>
    /// <param name="requestKey">Null: always a new training.</param>
    public static StartTrainingCommand ToCommand(this StartTrainingDto dto, long seed, string? requestKey)
    {
        var settings = dto.ToSettings();
        return new StartTrainingCommand(
            settings,
            seed,
            dto.Stages is null ? null : [.. dto.Stages.Select(stage => ToSettings(stage!, settings))],
            dto.Name,
            requestKey,
            // Only the opponent can have a model, so at most one of the two is true.
            UseRadiusOfModel: (dto.ModelId is not null && dto.VisionRadius is null) || dto.Enemies.UsesRadiusOfModel());
    }

    /// <summary>The settings that count for a proposal. The DTO must be valid.</summary>
    public static TrainingSettings ToSettings(this ProposedStagesQueryDto dto)
    {
        var amount = EpisodeSettingsMapping.ToAmount(dto.EnemyWay, dto.EnemyCount, dto.EnemyValue);
        var defaults = TrainingSettings.GetDefaults(ToMode(dto.Learns), hasEnemies: amount.Value > 0);
        return defaults with
        {
            BlockSharePercent = dto.BlockSharePercent ?? defaults.BlockSharePercent,
            ActorSpeed = dto.ActorSpeed!.Value,
            Enemies = defaults.Enemies with
            {
                Amount = amount,
                Speed = dto.EnemySpeed ?? defaults.Enemies.Speed,
                Distance = dto.EnemyDistance ?? defaults.Enemies.Distance,
            },
        };
    }

    public static TrainingDto ToDto(this TrainingProgress training)
    {
        var settings = training.Settings;
        var modelOfHero = settings.ModelId is null ? null : training.OpponentModel;
        return new TrainingDto
        {
            Id = training.Id,
            Name = training.Name,
            Experiment = training.Experiment?.ToDto(),
            State = training.State.ToString(),
            Learns = settings.Learns.ToString(),
            LearningsPerPhase = settings.LearningsPerPhase,
            Sides =
            [
                .. training.Sides.Select(side => new TrainingSideDto(
                    side.Side.ToString(),
                    side.Learnings,
                    side.HasUsableModel,
                    SeesEnemies: settings.GetInputVersion() == ModelInputVersion.WithEnemies)),
            ],
            BlockSharePercent = settings.BlockSharePercent,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            Brain = settings.ActorBrain?.ToString(),
            ModelId = settings.ModelId,
            ModelName = modelOfHero?.Name,
            ModelDeleted = modelOfHero?.IsDeleted is true,
            Enemies = ToDto(settings.Enemies, settings.Enemies.ModelId is null ? null : training.OpponentModel),
            ExitReward = ToDto(settings.ExitReward),
            CaughtPenalty = ToDto(settings.CaughtPenalty),
            Penalty = ToDto(settings.Penalty),
            WallPenalty = ToDto(settings.WallPenalty),
            EnemyRewards = ToDto(settings.EnemyRewards),
            ThresholdPercent = settings.ThresholdPercent,
            Seed = training.Seed,
            Stages = [.. training.Stages.Select(stage => ToDto(stage, settings))],
            LearningParameters = training.Trainer?.LearningParameters,
            Versions = training.Trainer?.Versions,
            Created = training.Created,
            Started = training.Started,
            Ended = training.Ended,
            RunningSeconds = training.RunningSeconds,
            SecondsPerEpisode = training.SecondsPerEpisode,
            TimeLeft = training.TimeLeft is { } left
                ? new TimeLeftDto(
                    left.State.ToString(),
                    left.StageSeconds,
                    left.TrainingSeconds,
                    left.Episodes,
                    left.Learnings,
                    left.SecondsPerEpisode)
                : null,
            Points = training.Points,
            ThresholdNotReached = training.ThresholdNotReached,
            Failure = training.Failure is { } failure
                ? new TrainingFailureDto(
                    failure.Reason.ToString(),
                    failure.Time,
                    failure.Stage,
                    failure.Episodes,
                    failure.TraceId,
                    failure.TrainerText)
                : null,
            HasUsableModel = training.HasUsableModel,
            Queue = training.Queue?.ToDto(),
        };
    }

    public static ListedRowDto ToDto(this ListedTraining training) =>
        new(training.Id, training.Name, training.State.ToString());

    public static TrainingSummaryDto ToDto(this TrainingSummary training) => new()
    {
        Id = training.Id,
        Name = training.Name,
        Experiment = training.Experiment?.ToDto(),
        State = training.State.ToString(),
        Sides = GetSides(training.Settings.Learns),
        CurrentStage = training.CurrentStage is { } stage ? ToDto(stage, training.Settings) : null,
        Created = training.Created,
        RunningSeconds = training.RunningSeconds,
        Points = training.Points,
        Queue = training.Queue?.ToDto(),
    };

    public static TrainingPointDto ToDto(this TrainingPointFigures point) => new()
    {
        Number = point.Number,
        Stage = point.Stage,
        RunningMilliseconds = point.RunningMilliseconds,
        TotalEpisodes = point.TotalEpisodes,
        TotalSteps = point.TotalSteps,
        Episodes = point.Episodes,
        Exits = point.Exits,
        Catches = point.Catches,
        TurnLimits = point.TurnLimits,
        Steps = point.Steps,
        Collisions = point.Collisions is { } sums
            ? new CollisionSumsDto(
                sums.BlockedSteps, sums.WalkedIntoEnemy, sums.EnemySteps, sums.EnemyStepsBlockedByEnemy)
            : null,
        Sides =
        [
            .. point.Sides.Select(side => new TrainingPointSideDto(
                side.Side.ToString(), side.RewardSum, side.RewardEpisodes, side.Randomness, side.Prediction)),
        ],
    };

    /// <param name="stage">The proposed one.</param>
    /// <param name="enemyCount">For its size, see <see cref="TrainingSettings.GetEnemyCount(TrainingStageSettings)"/>.</param>
    public static ProposedStageDto ToDto(this TrainingStageSettings stage, int enemyCount) =>
        new(stage.Width, stage.Height, stage.Episodes, stage.MaxTurns, stage.WithEnemies, enemyCount);

    /// <summary>What a form needs to know about a mode.</summary>
    public static TrainingModeDto ToDto(this LearningMode mode) => new()
    {
        Learns = mode.ToString(),
        Sides = GetSides(mode),
        CanHaveStagesWithoutEnemies = !mode.NeedsEnemies(),
        Episodes = ProposedStages.GetDefaultEpisodes(mode),
        WithoutEnemies = mode.NeedsEnemies() ? null : ToDefaults(TrainingSettings.GetDefaults(mode, hasEnemies: false)),
        WithEnemies = ToDefaults(TrainingSettings.GetDefaults(mode, hasEnemies: true)),
    };

    /// <summary>The name must be valid. Null: the default.</summary>
    public static LearningMode ToMode(string? name) =>
        name is null ? new TrainingSettings().Learns : Enum.Parse<LearningMode>(name, ignoreCase: true);

    private static TrainingSettings ToSettings(this StartTrainingDto dto)
    {
        var amount = dto.Enemies.ToAmount();
        var defaults = TrainingSettings.GetDefaults(ToMode(dto.Learns), hasEnemies: amount.Value > 0);
        return defaults with
        {
            LearningsPerPhase = dto.LearningsPerPhase ?? defaults.LearningsPerPhase,
            BlockSharePercent = dto.BlockSharePercent ?? defaults.BlockSharePercent,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            VisionRadius = dto.VisionRadius ?? defaults.VisionRadius,
            ActorBrain = EpisodeSettingsMapping.ToBrain(dto.Brain) ?? defaults.ActorBrain,
            ModelId = dto.ModelId,
            Enemies = defaults.Enemies with
            {
                Amount = amount,
                Distance = dto.Enemies?.Distance ?? defaults.Enemies.Distance,
                Speed = dto.Enemies?.Speed ?? defaults.Enemies.Speed,
                VisionRadius = dto.Enemies?.VisionRadius ?? defaults.Enemies.VisionRadius,
                Brain = EpisodeSettingsMapping.ToBrain(dto.Enemies?.Brain) ?? defaults.Enemies.Brain,
                ModelId = dto.Enemies?.ModelId,
            },
            ExitReward = dto.ExitReward ?? defaults.ExitReward,
            CaughtPenalty = dto.CaughtPenalty ?? defaults.CaughtPenalty,
            Penalty = dto.Penalty ?? defaults.Penalty,
            WallPenalty = dto.WallPenalty ?? defaults.WallPenalty,
            EnemyRewards = defaults.EnemyRewards is { } rewards
                ? new EnemyRewardSettings
                {
                    CatchReward = dto.EnemyRewards?.CatchReward ?? rewards.CatchReward,
                    CatchBonus = dto.EnemyRewards?.CatchBonus ?? rewards.CatchBonus,
                    ExitPenalty = dto.EnemyRewards?.ExitPenalty ?? rewards.ExitPenalty,
                    Penalty = dto.EnemyRewards?.Penalty ?? rewards.Penalty,
                    WallPenalty = dto.EnemyRewards?.WallPenalty ?? rewards.WallPenalty,
                }
                : null,
            ThresholdPercent = dto.ThresholdPercent ?? defaults.ThresholdPercent,
        };
    }

    private static TrainingStageSettings ToSettings(StartTrainingStageDto dto, TrainingSettings settings)
    {
        var (width, height) = (dto.Width!.Value, dto.Height!.Value);
        var withEnemies = dto.WithEnemies ?? settings.HasEnemies;
        return new TrainingStageSettings(
            width,
            height,
            dto.Episodes ?? ProposedStages.GetDefaultEpisodes(settings.Learns),
            dto.MaxTurns ?? ProposedStages.GetDefaultTurns(width, height, settings, withEnemies, dto.EnemyCount),
            withEnemies,
            dto.EnemyCount);
    }

    private static TrainingExperimentDto ToDto(this TrainingExperiment experiment) =>
        new(experiment.Id, experiment.Name, experiment.Variant);

    private static EnemiesDto ToDto(TrainingEnemySettings enemies, UsedModel? model) => new()
    {
        Way = enemies.Amount.Way.ToString(),
        Value = enemies.Amount.GetValueForDto(),
        Count = enemies.Count,
        Distance = enemies.Distance,
        Speed = enemies.Speed,
        VisionRadius = enemies.VisionRadius,
        Brain = enemies.Brain?.ToString(),
        ModelId = enemies.ModelId,
        ModelName = model?.Name,
        ModelDeleted = model?.IsDeleted is true,
    };

    private static TrainingDefaultsDto ToDefaults(TrainingSettings defaults) => new()
    {
        LearningsPerPhase = defaults.LearningsPerPhase,
        Brain = defaults.ActorBrain?.ToString(),
        EnemyBrain = defaults.Enemies.Brain?.ToString(),
        ExitReward = defaults.ExitReward,
        CaughtPenalty = defaults.CaughtPenalty,
        Penalty = defaults.Penalty,
        WallPenalty = defaults.WallPenalty,
        EnemyRewards = ToDto(defaults.EnemyRewards),
        ThresholdPercent = defaults.ThresholdPercent,
        VaryingSettings = [.. VaryingSettings.GetAll(defaults.Learns, defaults.HasEnemies).Select(setting => setting.ToString())],
    };

    private static EnemyRewardsDto? ToDto(EnemyRewardSettings? rewards) => rewards is null
        ? null
        : new EnemyRewardsDto
        {
            CatchReward = ToDto(rewards.CatchReward),
            CatchBonus = ToDto(rewards.CatchBonus),
            ExitPenalty = ToDto(rewards.ExitPenalty),
            Penalty = ToDto(rewards.Penalty),
            WallPenalty = ToDto(rewards.WallPenalty),
        };

    /// <summary>The database fills up the decimals with zeros.</summary>
    private static decimal? ToDto(decimal? reward) =>
        reward is { } value ? RecordingMapping.WithoutZerosAtTheEnd(value) : null;

    private static string[] GetSides(LearningMode mode) => [.. mode.GetSides().Select(side => side.ToString())];

    private static TrainingStageDto ToDto(TrainingStageProgress stage, TrainingSettings settings) => new()
    {
        Number = stage.Number,
        Width = stage.Settings.Width,
        Height = stage.Settings.Height,
        EpisodesToPlay = stage.Settings.Episodes,
        MaxTurns = stage.Settings.MaxTurns,
        WithEnemies = stage.Settings.WithEnemies,
        EnemyCount = settings.GetEnemyCount(stage.Settings),
        IsEnemyCountTyped = stage.Settings.EnemyCount is not null,
        ThresholdPercent = settings.GetThreshold(stage.Settings),
        Games = stage.Games,
        StepsPerGame = stage.StepsPerGame,
        State = stage.State.ToString(),
        Episodes = stage.Episodes,
        FoundExitRate = stage.FoundExitRate,
        CaughtRate = stage.CaughtRate,
        TurnLimitRate = stage.TurnLimitRate,
        BlockedSteps = stage.BlockedSteps?.ToDto(),
        WalkedIntoEnemy = stage.WalkedIntoEnemy?.ToDto(),
        EnemiesInEachOthersWay = stage.EnemiesInEachOthersWay?.ToDto(),
        GamesWithFewerEnemies = stage.GamesWithFewerEnemies,
        AverageWonSteps = stage.AverageWonSteps,
        RunningSeconds = stage.RunningSeconds,
        SecondsPerEpisode = stage.SecondsPerEpisode,
    };
}
