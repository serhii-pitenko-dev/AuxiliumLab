using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.UnitTests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    public static readonly EnemyRewardsDto EnemyRewards =
        new() { CatchReward = 1, CatchBonus = 0.2m, ExitPenalty = -1, Penalty = -1, WallPenalty = 0 };

    public static readonly OptionsDto Options = new()
    {
        Processors = 24,
        Brains = ["Random", "GoRight", "TrainedModel"],
        DefaultBrain = "Random",
        Episodes = new LimitsDto(1, 1_000_000, null),
        Width = new LimitsDto(2, 150, 10),
        Height = new LimitsDto(2, 100, 10),
        BlockSharePercent = new LimitsDto(0, 90, 20),
        MaxTurns = new LimitsDto(1, 10_000, 100),
        ActorSpeed = new LimitsDto(1, 10, 3),
        VisionRadius = new LimitsDto(-1, 100, 5),
        Threads = new LimitsDto(1, 24, 12),
        Enemies = new EnemyOptionsDto
        {
            Ways = ["FixedNumber", "PercentOfCells", "Per10x10ByArea", "Per10x10BySide"],
            Count = new LimitsDto(0, 50, 0),
            Value = new DecimalLimitsDto(0, 50, 0),
            ValueDecimals = 2,
            Distance = new LimitsDto(1, 100, 5),
            Speed = new LimitsDto(1, 10, 2),
            VisionRadius = new LimitsDto(-1, 100, 5),
            Brains = ["Random", "Chaser", "TrainedModel"],
            DefaultBrain = "Chaser",
        },
        MaxEpisodeSteps = 100_000,
        Recording = new RecordingOptionsDto
        {
            Outcomes = ["ExitReached", "TurnLimitReached", "Caught"],
            Steps = new LimitsDto(1, 100_000, null),
            Path = new LimitsDto(1, 1_000, null),
            PathDecimals = 2,
            Maximum = new LimitsDto(1, 1_000, 100),
        },
        Training = new TrainingOptionsDto
        {
            Modes =
            [
                new TrainingModeDto
                {
                    Learns = "Hero",
                    Sides = [ActorSides.Hero],
                    CanHaveStagesWithoutEnemies = true,
                    Episodes = 10_000,
                    WithoutEnemies = new TrainingDefaultsDto
                    {
                        LearningsPerPhase = null, Brain = null, EnemyBrain = null, ExitReward = 1, CaughtPenalty = null,
                        Penalty = -1, WallPenalty = 0,
                        EnemyRewards = null, ThresholdPercent = 55,
                        VaryingSettings =
                        [
                            "BlockSharePercent", "ActorSpeed", "VisionRadius",
                            "ThresholdPercent", "ExitReward", "Penalty", "WallPenalty",
                        ],
                    },
                    WithEnemies = new TrainingDefaultsDto
                    {
                        LearningsPerPhase = null, Brain = null, EnemyBrain = "Chaser", ExitReward = 1, CaughtPenalty = -1,
                        Penalty = -1, WallPenalty = 0,
                        EnemyRewards = null, ThresholdPercent = 30,
                        VaryingSettings =
                        [
                            "BlockSharePercent", "ActorSpeed", "VisionRadius",
                            "ThresholdPercent",
                            "ExitReward", "CaughtPenalty", "Penalty", "WallPenalty",
                            "EnemyValue", "EnemyDistance", "EnemySpeed", "EnemyVisionRadius", "EnemyBrain",
                        ],
                    },
                },
                new TrainingModeDto
                {
                    Learns = "Enemies",
                    Sides = [ActorSides.Enemy],
                    CanHaveStagesWithoutEnemies = false,
                    Episodes = 30_000,
                    WithoutEnemies = null,
                    WithEnemies = new TrainingDefaultsDto
                    {
                        LearningsPerPhase = null, Brain = "GoRight", EnemyBrain = null, ExitReward = null, CaughtPenalty = null,
                        Penalty = null, WallPenalty = null, EnemyRewards = EnemyRewards, ThresholdPercent = 30,
                        VaryingSettings =
                        [
                            "BlockSharePercent", "ActorSpeed", "VisionRadius",
                            "ActorBrain", "ThresholdPercent",
                            "EnemyValue", "EnemyDistance", "EnemySpeed", "EnemyVisionRadius",
                            "EnemyCatchReward", "EnemyCatchBonus", "EnemyExitPenalty", "EnemyPenalty", "EnemyWallPenalty",
                        ],
                    },
                },
                new TrainingModeDto
                {
                    Learns = "BothInTurns",
                    Sides = [ActorSides.Hero, ActorSides.Enemy],
                    CanHaveStagesWithoutEnemies = false,
                    Episodes = 10_000,
                    WithoutEnemies = null,
                    WithEnemies = new TrainingDefaultsDto
                    {
                        LearningsPerPhase = 3, Brain = null, EnemyBrain = null, ExitReward = 1, CaughtPenalty = -1,
                        Penalty = -1, WallPenalty = 0,
                        EnemyRewards = EnemyRewards, ThresholdPercent = null,
                        VaryingSettings =
                        [
                            "BlockSharePercent", "ActorSpeed", "VisionRadius",
                            "LearningsPerPhase",
                            "ExitReward", "CaughtPenalty", "Penalty", "WallPenalty",
                            "EnemyValue", "EnemyDistance", "EnemySpeed", "EnemyVisionRadius",
                            "EnemyCatchReward", "EnemyCatchBonus", "EnemyExitPenalty", "EnemyPenalty", "EnemyWallPenalty",
                        ],
                    },
                },
                new TrainingModeDto
                {
                    Learns = "BothAtOnce",
                    Sides = [ActorSides.Hero, ActorSides.Enemy],
                    CanHaveStagesWithoutEnemies = false,
                    Episodes = 10_000,
                    WithoutEnemies = null,
                    WithEnemies = new TrainingDefaultsDto
                    {
                        LearningsPerPhase = null, Brain = null, EnemyBrain = null, ExitReward = 1, CaughtPenalty = -1,
                        Penalty = -1, WallPenalty = 0,
                        EnemyRewards = EnemyRewards, ThresholdPercent = null,
                        VaryingSettings =
                        [
                            "BlockSharePercent", "ActorSpeed", "VisionRadius",
                            "ExitReward", "CaughtPenalty", "Penalty", "WallPenalty",
                            "EnemyValue", "EnemyDistance", "EnemySpeed", "EnemyVisionRadius",
                            "EnemyCatchReward", "EnemyCatchBonus", "EnemyExitPenalty", "EnemyPenalty", "EnemyWallPenalty",
                        ],
                    },
                },
            ],
            LearningsPerPhase = new LimitsDto(1, 100, 3),
            Width = new LimitsDto(2, 150, null),
            Height = new LimitsDto(1, 100, null),
            ProposalWidth = new LimitsDto(10, 150, 30),
            ProposalHeight = new LimitsDto(10, 100, 30),
            Stages = new LimitsDto(1, 10, null),
            BlockSharePercent = new LimitsDto(0, 50, 20),
            ActorSpeed = new LimitsDto(1, 10, 3),
            VisionRadius = new LimitsDto(1, 10, 5),
            ExitReward = new DecimalLimitsDto(0.1m, 100m, 1m),
            Penalty = new DecimalLimitsDto(-100m, 0m, -1m),
            WallPenalty = new DecimalLimitsDto(-1m, 0m, 0m),
            CatchBonus = new DecimalLimitsDto(0m, 100m, 0.2m),
            RewardDecimals = 2,
            WallPenaltyDecimals = 4,
            ThresholdPercent = new LimitsDto(1, 100, 55),
            ThresholdPercentWithoutEnemies = 80,
            LatestEpisodes = 1000,
            Episodes = new LimitsDto(100, 1_000_000, 10_000),
            MaxTurns = new LimitsDto(1, 10_000, null),
            MaxEpisodeSteps = 20_000,
            Rollout = new RolloutRulesDto(3, 2048, 16_384, 1, 8, 8, 8192),
            MaxNameLength = 50,
            Variants = new LimitsDto(2, 10, null),
            MaxExperimentNameLength = 46,
        },
    };

    public static readonly EnemiesDto NoEnemies =
        new() { Way = "FixedNumber", Value = null, Count = 0, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser" };

    /// <summary>What Host proposes for 30x30.</summary>
    public static readonly IReadOnlyList<ProposedStageDto> ProposedStages =
        [new(10, 10, 10_000, 200, false, 0), new(20, 20, 10_000, 400, false, 0), new(30, 30, 10_000, 600, false, 0)];

    public static SeriesDto CreateSeries(long id, string state) => new()
    {
        Id = id,
        State = state,
        Episodes = 1000,
        Width = 30,
        Height = 20,
        BlockSharePercent = 20,
        MapSource = new MapSourceDto(MapSourceDto.Generated),
        Recording = new RecordingSettingsDto { Maximum = 100 },
        Recordings = 12,
        MaxTurns = 5000,
        ActorSpeed = 3,
        VisionRadius = 5,
        Brain = "Random",
        ModelId = null,
        ModelName = null,
        ModelDeleted = false,
        Enemies = NoEnemies,
        Seed = long.MinValue,
        Threads = null,
        RequestedThreads = null,
        UsedThreads = null,
        Done = 250,
        Left = 750,
        Won = 200,
        Lost = 49,
        Failed = 1,
        RunningSeconds = 125,
        SecondsPerEpisode = 0.5,
        EpisodesPerSecond = 1234.56,
        SecondsLeft = null,
        Created = Now,
        FirstStarted = null,
        Ended = null,
        FailureReason = null,
        LastErrorCode = null,
        Queue = null,
    };

    public static readonly PresetDto DefaultPreset = new()
    {
        Id = 1,
        Name = "Default",
        Width = 10,
        Height = 10,
        BlockSharePercent = 20,
        MaxTurns = 100,
        ActorSpeed = 3,
        VisionRadius = 5,
        Brain = "Random",
        ModelId = null,
        ModelName = null,
        Enemies = NoEnemies,
    };

    /// <summary>Figures of a series with won episodes. The average of the steps depends on the id.</summary>
    public static SeriesFiguresDto CreateFigures(SeriesDto series) => new()
    {
        Series = series,
        SuccessRate = 0.80321,
        Losses = [new LossCountDto("TurnLimitReached", series.Lost)],
        WonSteps = new ValueSpreadDto(1000.25 + series.Id, 900.5, 7, 4321),
        WonTurns = new ValueSpreadDto(33.33, 30, 3, 1441),
        BlockedSteps = new CountedShareDto(12_345, 100_000),
        EpisodesWithCollisions = series.Won + series.Lost,
        WalkedIntoEnemy = new CountedShareDto(0, 0),
        EnemiesInEachOthersWay = new CountedShareDto(0, 0),
        PathRatio = 1.2367,
    };

    public static readonly ModelDto Model = new(
        3, "PPO 30x30 b20 r7 #3", ActorSides.Hero, VisionRadius: 7, SeesEnemies: true, TrainingFailed: false);

    /// <summary>With the same id as <see cref="Model"/>: the side tells them apart.</summary>
    public static readonly ModelDto EnemyModel = Model with { Name = "PPO enemies #3", Side = ActorSides.Enemy, VisionRadius = 9 };

    /// <summary>A training with three stages of 10,000 episodes. Of a queued one all stages are waiting.</summary>
    public static TrainingDto CreateTraining(long id, string state, params TrainingStageDto[] stages) => new()
    {
        Id = id,
        Name = $"PPO 30x30 b20 r5 #{id}",
        Experiment = null,
        State = state,
        Learns = "Hero",
        LearningsPerPhase = null,
        Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: 0, HasUsableModel: false, SeesEnemies: false)],
        BlockSharePercent = 20,
        ActorSpeed = 3,
        VisionRadius = 5,
        Brain = null,
        ModelId = null,
        ModelName = null,
        ModelDeleted = false,
        Enemies = NoEnemies with { Brain = null },
        ExitReward = 1,
        CaughtPenalty = null,
        Penalty = -1,
        WallPenalty = 0,
        EnemyRewards = null,
        ThresholdPercent = 80,
        Seed = long.MaxValue,
        Stages = stages is [] ? [CreateStage(1), CreateStage(2), CreateStage(3)] : stages,
        LearningParameters = null,
        Versions = null,
        Created = Now,
        Started = null,
        Ended = null,
        RunningSeconds = 125,
        SecondsPerEpisode = 0.25,
        TimeLeft = null,
        Points = 0,
        ThresholdNotReached = false,
        Failure = null,
        HasUsableModel = false,
        Queue = null,
    };

    /// <summary>On a map of 10 x its number.</summary>
    public static TrainingStageDto CreateStage(
        int number, string state = TrainingStageStates.Waiting, long episodes = 0, double? found = null) => new()
    {
        Number = number,
        Width = number * 10,
        Height = number * 10,
        EpisodesToPlay = 10_000,
        MaxTurns = number * 200,
        WithEnemies = false,
        EnemyCount = 0,
        IsEnemyCountTyped = false,
        ThresholdPercent = 80,
        Games = 8,
        StepsPerGame = 2048,
        State = state,
        Episodes = episodes,
        FoundExitRate = found,
        CaughtRate = found is null ? null : 0,
        TurnLimitRate = 1 - found,
        BlockedSteps = found is null ? null : new CountedShareDto(1, 8),
        WalkedIntoEnemy = found is null ? null : new CountedShareDto(0, 0),
        EnemiesInEachOthersWay = found is null ? null : new CountedShareDto(0, 0),
        GamesWithFewerEnemies = null,
        AverageWonSteps = found is null ? null : 12.34,
        RunningSeconds = 60,
        SecondsPerEpisode = episodes == 0 ? null : 0.0125,
    };

    /// <summary>What the client throws when a series does not exist.</summary>
    public static ApiException SeriesNotFound() => new(ErrorCodes.SeriesNotFound, 404);

    /// <summary>What the client throws when values are refused.</summary>
    public static ApiException Refused(string field, string error, string code = ErrorCodes.ValidationFailed) => new(
        code,
        400,
        fieldErrors: new Dictionary<string, IReadOnlyList<string>> { [field] = [error] });

    /// <summary>What the client throws when the database cannot be used.</summary>
    public static ApiException NotReady() => new(ErrorCodes.DatabaseNotReady, 503);

    /// <summary>What the client throws when the database was lost during a command.</summary>
    public static ApiException Lost() => new(ErrorCodes.DatabaseLost, 503);

    /// <summary>A call that gets no answer. It obeys its token, like the client.</summary>
    public static async Task<T> NeverAsync<T>(CancellationToken cancellationToken)
    {
        // Not Task.Delay: its cancellation goes on in another thread, after the test has moved the clock again.
        var answer = new TaskCompletionSource<T>();
        await using var registration = cancellationToken.Register(() => answer.TrySetCanceled(cancellationToken));
        return await answer.Task;
    }
}
