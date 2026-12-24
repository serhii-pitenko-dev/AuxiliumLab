using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.UnitTests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    public static readonly OptionsDto Options = new()
    {
        Processors = 24,
        Brains = ["Random", "GoRight"],
        DefaultBrain = "Random",
        Episodes = new LimitsDto(1, 1_000_000, null),
        Width = new LimitsDto(2, 100, 10),
        Height = new LimitsDto(2, 100, 10),
        BlockSharePercent = new LimitsDto(0, 90, 20),
        MaxTurns = new LimitsDto(1, 10_000, 100),
        ActorSpeed = new LimitsDto(1, 10, 3),
        VisionRadius = new LimitsDto(-1, 100, 5),
        Threads = new LimitsDto(1, 24, 12),
        Recording = new RecordingOptionsDto
        {
            Outcomes = ["ExitReached", "TurnLimitReached"],
            Steps = new LimitsDto(1, 100_000, null),
            Path = new LimitsDto(1, 1_000, null),
            PathDecimals = 2,
            Maximum = new LimitsDto(1, 1_000, 100),
        },
        Training = new TrainingOptionsDto
        {
            LargestMap = new LimitsDto(10, 100, 30),
            SideStep = 10,
            BlockSharePercent = new LimitsDto(0, 50, 20),
            ActorSpeed = new LimitsDto(1, 10, 3),
            VisionRadius = new LimitsDto(1, 10, 5),
            ExitReward = new DecimalLimitsDto(0.1m, 100m, 1m),
            Penalty = new DecimalLimitsDto(-100m, 0m, -1m),
            RewardDecimals = 2,
            ThresholdPercent = new LimitsDto(1, 100, 80),
            Episodes = new LimitsDto(100, 1_000_000, 10_000),
            MaxTurns = new LimitsDto(1, 10_000, null),
            DefaultTurnsPerSide = 20,
            MaxEpisodeSteps = 20_000,
            Rollout = new RolloutRulesDto(3, 2048, 16_384, 1, 8),
            MaxNameLength = 50,
        },
    };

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
        Seed = long.MinValue,
        Threads = null,
        Done = 250,
        Left = 750,
        Won = 200,
        Lost = 49,
        Failed = 1,
        RunningSeconds = 125,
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
    };

    /// <summary>Figures of a series with won episodes. The average of the steps depends on the id.</summary>
    public static SeriesFiguresDto CreateFigures(SeriesDto series) => new()
    {
        Series = series,
        SuccessRate = 0.80321,
        Losses = [new LossCountDto("TurnLimitReached", series.Lost)],
        WonSteps = new ValueSpreadDto(1000.25 + series.Id, 900.5, 7, 4321),
        WonTurns = new ValueSpreadDto(33.33, 30, 3, 1441),
        BlockedStepShare = 0.12345,
        PathRatio = 1.2367,
    };

    /// <summary>What the client throws when a series does not exist.</summary>
    public static ApiException SeriesNotFound() => new(ErrorCodes.SeriesNotFound, 404);

    /// <summary>What the client throws when values are refused.</summary>
    public static ApiException Refused(string field, string error) => new(
        ErrorCodes.ValidationFailed,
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
