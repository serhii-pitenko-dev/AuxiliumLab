using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training;

/// <summary>The values of a <see cref="TrainingDto"/> in words.</summary>
internal static class TrainingTexts
{
    /// <summary>Under the stages, before and after the start.</summary>
    public const string EpisodesRemark =
        "The number of episodes is a minimum: the last rollout is played to its end.";

    /// <summary>50x10</summary>
    public static string GetSize(int? width, int? height) => $"{width}x{height}";

    /// <summary>2. 50x10: a training can have the same size twice.</summary>
    public static string GetStage(TrainingStageDto stage) =>
        $"{stage.Number}. {GetSize(stage.Width, stage.Height)}";

    /// <summary>99.8%</summary>
    public static string GetFoundExits(double? share) => share is { } value ? Format.Percent(value) : Format.None;

    /// <summary><c>10,412 / 10,000</c></summary>
    public static string GetEpisodes(TrainingStageDto stage) =>
        $"{Format.Count(stage.Episodes)} / {Format.Count(stage.EpisodesToPlay)}";

    /// <summary>For the bar: full at the number of the settings, also when more episodes have ended.</summary>
    public static double GetDonePercent(TrainingStageDto stage) =>
        Math.Min(100, 100.0 * stage.Episodes / stage.EpisodesToPlay);

    /// <summary>The API leaves the stage in which a training has failed as running.</summary>
    public static string GetStageState(TrainingDto training, TrainingStageDto stage) => stage.State switch
    {
        TrainingStageStates.Waiting => "waiting",
        TrainingStageStates.Running => training.State == TrainingStates.Failed ? "failed" : "running",
        TrainingStageStates.Reached => "reached",
        TrainingStageStates.NotReached => "not reached",
        _ => stage.State,
    };

    /// <summary>The stage that the model learns on now, null when it does not learn.</summary>
    public static TrainingStageDto? GetCurrentStage(TrainingDto training) =>
        training.State == TrainingStates.Running
            ? training.Stages.FirstOrDefault(stage => stage.State == TrainingStageStates.Running)
            : null;

    /// <summary>What happens with the training now, or how it ended.</summary>
    public static string GetSummary(TrainingDto training) => training.State switch
    {
        TrainingStates.Queued => "Queued.",
        TrainingStates.Running => GetCurrentStage(training) is { } stage
            ? $"Running: the model learns in stage {GetStage(stage)} now. The training has {training.Stages.Count} stages."
            : "Running: the next stage is about to start.",
        TrainingStates.Completed when training.ThresholdNotReached =>
            "Completed early, threshold not reached: two stages one after another have found fewer than "
            + $"{training.ThresholdPercent}% of the exits.",
        TrainingStates.Completed => "Completed: all stages are done.",
        TrainingStates.Failed => "Failed.",
        _ => training.State,
    };

    /// <param name="code">Of a <see cref="TrainingFailureDto"/>.</param>
    public static string GetFailure(string code) => code switch
    {
        "TrainerNotAvailable" =>
            "The trainer could not be reached, or was not free within 1 minute, when it was the turn of the training.",
        "TrainerFailed" => "The trainer reported an error, was gone or silent, or sent a model that cannot be used.",
        "Interrupted" => "Host or the database went down while the training ran.",
        "EngineFailed" => "Host failed while it played or saved. The details are in the log of Host.",
        _ => "The reason is unknown.",
    };

    public static IReadOnlyList<(string Label, string Value)> GetFailureLines(TrainingDto training, TimeZoneInfo zone)
    {
        if (training.Failure is not { } failure)
        {
            return [];
        }

        var stage = training.Stages.FirstOrDefault(item => item.Number == failure.Stage);
        return
        [
            ("Code", failure.Code),
            ("Time", Format.LocalTime(failure.Time, zone)),
            ("Stage", stage is null ? "before the first one" : GetStage(stage)),
            ("Saved episodes of the stage", failure.Episodes is { } episodes ? Format.Count(episodes) : Format.None),
        ];
    }

    /// <summary>Everything that was given at the start, except the stages, and the times.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetSettings(TrainingDto training, TimeZoneInfo zone) =>
    [
        ("Id", training.Id.ToString(Format.Culture)),
        ("Block share", $"{training.BlockSharePercent}%"),
        ("Actor speed", $"{training.ActorSpeed} steps per turn"),
        ("Vision radius", SeriesTexts.GetVision(training.VisionRadius)),
        ("Reward for the exit", training.ExitReward.ToString("0.##", Format.Culture)),
        ("Penalty for an episode without the exit", training.Penalty.ToString("0.##", Format.Culture)),
        ("Threshold", $"{training.ThresholdPercent}% of found exits"),
        ("Seed", training.Seed.ToString(Format.Culture)),
        ("Created", Format.LocalTime(training.Created, zone)),
        ("Started", GetTime(training.Started, zone)),
        ("Ended", GetTime(training.Ended, zone)),
        ("Running time", Format.Duration(training.RunningSeconds)),
    ];

    /// <summary>What the trainer has reported, by name. Empty before the first stage.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetReported(IReadOnlyDictionary<string, string>? values) =>
        values is null
            ? []
            : [.. values.OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => (value.Key, value.Value))];

    private static string GetTime(DateTimeOffset? time, TimeZoneInfo zone) =>
        time is { } value ? Format.LocalTime(value, zone) : Format.None;
}
