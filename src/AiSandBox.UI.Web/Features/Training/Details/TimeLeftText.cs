using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Details;

/// <summary>About how long a running training will still take, in words.</summary>
internal static class TimeLeftText
{
    private const string NotKnown = "not known yet";

    /// <summary>
    /// Of the running stage <c>about 12 min</c>, of a waiting one <c>roughly 1 h 25 min</c>. A dash for all others, and for all when
    /// the training is not running: the stage in which it has failed stays Running.
    /// </summary>
    public static string GetStage(TrainingDto training, TrainingStageDto stage) => (Find(training), stage.State) switch
    {
        ({ } left, TrainingStageStates.Running) => GetRunningStage(left),
        ({ } left, TrainingStageStates.Waiting) => GetRoughly(stage.EpisodesToPlay * left.SecondsPerEpisode),
        _ => Format.None,
    };

    /// <summary>
    /// Of the whole training; in the last stage that is the time of the stage, so that there is only one number. Null when the
    /// training is not running.
    /// </summary>
    public static string? GetTraining(TrainingDto training) => Find(training) is { } left
        ? "Time left for the whole training: "
            + $"{(HasWaiting(training) ? GetRoughly(left.TrainingSeconds) : GetRunningStage(left))}."
        : null;

    /// <summary>
    /// Of an experiment, for the running and all waiting variants: <c>Time left for the whole experiment: roughly 7 min.</c> Null when no
    /// variant runs.
    /// </summary>
    public static string? GetExperiment(ExperimentTimeLeftDto? left) =>
        left is null ? null : $"Time left for the whole experiment: {GetRoughly(left.Seconds)}.";

    public static readonly SettingText HelpOfExperiment = new(
        "Time left",
        "The time left of the running variant, and for every waiting one the average running time of the completed ones. Before one is "
        + "completed, that of the running one is used. Other trainings and series in the queue are not in it.");

    /// <summary>Where the numbers come from, for the tooltips.</summary>
    public static SettingText GetHelp(TrainingDto training)
    {
        const string label = "Time left";
        if (Find(training) is not { } left)
        {
            return new SettingText(label, "Shown only while the training is running.");
        }

        var source = left.Episodes > 0
            ? $"Calculated from the latest {Format.Count(left.Episodes)} episodes and {Format.Count(left.Learnings)} learnings "
                + "of the running stage."
            : "Known after at least 3 learnings and 30 ended episodes of the running stage.";
        return new SettingText(
            label,
            source
            + (training.Stages.Any(item => item.WithEnemies)
                ? ""
                : " The last rollout of a stage is played to its end, so it can take a bit longer.")
            + (HasWaiting(training)
                ? " The times of the waiting stages and of the whole training are rough: usually too low while larger maps are still "
                    + "to come, and too high when the training ends early below its threshold."
                : ""));
    }

    /// <summary>
    /// <c>less than a minute</c>, <c>12 min</c>, from an hour on in steps of 5 minutes: <c>1 h 25 min</c>, <c>2 d 3 h</c>. Halves go
    /// up.
    /// </summary>
    public static string Round(double seconds)
    {
        if (seconds < 60)
        {
            return "less than a minute";
        }

        var minutes = seconds / 60;
        var step = minutes < 60 ? 1 : 5;
        var rounded = (long)Math.Floor((minutes / step) + 0.5) * step;
        var (days, hours, rest) = (rounded / (24 * 60), rounded / 60 % 24, rounded % 60);
        string?[] parts =
        [
            days > 0 ? $"{Format.Count(days)} d" : null, hours > 0 ? $"{hours} h" : null, rest > 0 ? $"{rest} min" : null,
        ];
        return string.Join(' ', parts.OfType<string>());
    }

    private static TimeLeftDto? Find(TrainingDto training) =>
        training.State == TrainingStates.Running ? training.TimeLeft : null;

    private static bool HasWaiting(TrainingDto training) =>
        training.Stages.Any(stage => stage.State == TrainingStageStates.Waiting);

    private static string GetRunningStage(TimeLeftDto left) => left switch
    {
        { State: TimeLeftStates.Finishing } => "finishing",
        { StageSeconds: { } seconds } => seconds < 60 ? Round(seconds) : $"about {Round(seconds)}",
        _ => NotKnown,
    };

    private static string GetRoughly(double? seconds) => seconds is { } value ? $"roughly {Round(value)}" : NotKnown;
}
