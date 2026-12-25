using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Run;

/// <summary>A live run in words.</summary>
internal static class LiveRunTexts
{
    /// <summary>How far Host is: <c>Host has played 534 steps, exit reached</c></summary>
    public static string GetProgress(EpisodeProgress progress)
    {
        var steps = $"Host has played {JournalTexts.GetCount(progress.Steps, "step")}";
        return progress.End switch
        {
            null => $"{steps}, still running",
            { Failure: { } failure } => $"{steps}, failed at step {Format.Count(failure.Step)}",
            { Outcome: { } outcome } => $"{steps}, {SeriesTexts.GetOutcome(outcome)}",
            _ => $"{steps}, stopped",
        };
    }

    /// <summary>The settings and the seed in one line.</summary>
    public static string GetSettings(LiveRunDto liveRun) => string.Join(
        " · ",
        $"{liveRun.Width} x {liveRun.Height}",
        $"{liveRun.BlockSharePercent}% blocks",
        $"at most {JournalTexts.GetCount(liveRun.MaxTurns, "turn")}",
        $"speed {liveRun.ActorSpeed}",
        $"vision {SeriesTexts.GetVision(liveRun.VisionRadius)}",
        SeriesTexts.GetBrain(liveRun.Brain, liveRun.ModelName, liveRun.ModelDeleted),
        $"seed {liveRun.Seed.ToString(Format.Culture)}");
}
