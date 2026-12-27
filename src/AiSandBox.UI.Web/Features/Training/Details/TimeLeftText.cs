using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Details;

/// <summary>About how long a running training will still take, in words.</summary>
/// <param name="Text">For the stage and, while others are waiting, roughly for the whole training.</param>
/// <param name="Explanation">Where the numbers come from, for the tooltip.</param>
internal sealed record TimeLeftText(string Text, string Explanation)
{
    private const string NotKnown = "not known yet";

    /// <summary>Null when the training is not running.</summary>
    public static TimeLeftText? Create(TrainingDto training)
    {
        if (training.TimeLeft is not { } left)
        {
            return null;
        }

        var stage = left switch
        {
            { State: TimeLeftStates.Finishing } => "finishing",
            { StageSeconds: { } seconds } => seconds < 60 ? Round(seconds) : $"about {Round(seconds)}",
            _ => NotKnown,
        };
        var whole = left.TrainingSeconds is { } all ? $"roughly {Round(all)}" : NotKnown;
        var hasWaiting = training.Stages.Any(item => item.State == TrainingStageStates.Waiting);
        var text = hasWaiting
            ? $"Time left: this stage {stage}, the whole training {whole}."
            : $"Time left: {stage}.";
        var source = left.Episodes > 0
            ? $"Calculated from the latest {Format.Count(left.Episodes)} episodes and {Format.Count(left.Learnings)} learnings "
                + "of this stage."
            : "Known after at least 3 learnings and 30 ended episodes of this stage.";
        return new TimeLeftText(
            text,
            source
            + (training.Stages.Any(item => item.WithEnemies)
                ? ""
                : " The last rollout of a stage is played to its end, so it can take a bit longer.")
            + (hasWaiting
                ? " The time of the whole training is rough: usually too low while larger maps are still to come, and too high when "
                    + "the training ends early below its threshold."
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
}
