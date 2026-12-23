using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>The lines of the journal.</summary>
internal static class JournalTexts
{
    /// <summary><c>Step 12 · Turn 4 · Actor 1: right (2,3) → (3,3)</c></summary>
    /// <param name="step">The step.</param>
    /// <param name="exit">The step into this cell reaches the exit.</param>
    public static string GetLine(ViewedStepDto step, PositionDto? exit) =>
        $"Step {Format.Count(step.Number)} · Turn {Format.Count(step.Turn)} · Actor {step.Actor}: {GetAction(step, exit)}";

    /// <summary>The last line: how the episode ended. A TraceId is not in it.</summary>
    /// <param name="end">How it ended.</param>
    /// <param name="steps">All steps of the episode.</param>
    public static string GetEnd(EpisodeEnd end, int steps) => end switch
    {
        { Failure: { } failure } =>
            $"Failed at step {Format.Count(failure.Step)}: {ErrorTexts.Get(failure.Code)} ({failure.Code})",
        { Outcome: null } => $"Stopped after {GetCount(steps, "step")}",
        { Outcome: EpisodeOutcomes.ExitReached } => $"Exit reached in {GetLength(end, steps)}",
        { Outcome: EpisodeOutcomes.TurnLimitReached } => $"Turn limit reached after {GetLength(end, steps)}",
        _ => $"{end.Outcome} after {GetLength(end, steps)}",
    };

    /// <summary>(2,3)</summary>
    public static string GetCell(PositionDto cell) => $"({cell.X},{cell.Y})";

    /// <summary>1 step, 1,234 steps</summary>
    /// <param name="count">How many.</param>
    /// <param name="what">The word for one.</param>
    public static string GetCount(int count, string what) => $"{Format.Count(count)} {what}{(count == 1 ? "" : "s")}";

    private static string GetLength(EpisodeEnd end, int steps) =>
        $"{GetCount(end.Turns, "turn")}, {GetCount(steps, "step")}";

    private static string GetAction(ViewedStepDto step, PositionDto? exit)
    {
        var from = GetCell(step.ActorPosition);
        switch (step.Result)
        {
            case StepResults.Blocked:
                return $"{step.Action}, blocked at {from}";
            case StepResults.Stayed:
                return $"{step.Action}, turn ended";
            default:
                var to = step.GetCellAfter();
                return $"{step.Action} {from} → {GetCell(to)}{(to == exit ? ", exit reached" : "")}";
        }
    }
}
