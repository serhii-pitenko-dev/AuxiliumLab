using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Run;

/// <summary>A <see cref="LiveRunDto"/> in words.</summary>
internal static class LiveRunTexts
{
    /// <summary>How far Host is: <c>534 steps played, exit reached</c></summary>
    public static string GetProgress(LiveRunDto liveRun)
    {
        var steps = $"{JournalTexts.GetCount(liveRun.Steps, "step")} played";
        return liveRun.State switch
        {
            LiveRunStates.Running => $"{steps}, still running",
            LiveRunStates.Completed when liveRun.Outcome is { } outcome => $"{steps}, {SeriesTexts.GetOutcome(outcome)}",
            LiveRunStates.Stopped => $"{steps}, stopped",
            LiveRunStates.Failed when liveRun.Failure is { } failure =>
                $"{steps}, failed at step {Format.Count(failure.Step)}",
            _ => $"{steps}, {liveRun.State}",
        };
    }

    /// <summary>The settings and the seed in one line.</summary>
    public static string GetSettings(LiveRunDto liveRun) => string.Join(
        " · ",
        $"{liveRun.Width} x {liveRun.Height}",
        $"{liveRun.BlockSharePercent}% blocks",
        $"at most {JournalTexts.GetCount(liveRun.MaxTurns, "turn")}",
        $"speed {liveRun.ActorSpeed}",
        liveRun.Brain,
        $"seed {liveRun.Seed.ToString(Format.Culture)}");
}
