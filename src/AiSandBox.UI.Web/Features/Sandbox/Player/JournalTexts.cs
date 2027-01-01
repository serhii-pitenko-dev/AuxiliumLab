using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>The lines of the journal.</summary>
internal static class JournalTexts
{
    /// <summary>
    /// <c>Step 12 · Turn 4 · Actor 1: right (2,3) → (3,3)</c>, with enemies <c>Hero</c> or <c>Enemy 2</c> as the actor.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="exit">The step into this cell reaches the exit.</param>
    /// <param name="map">Says who the actor is.</param>
    public static string GetLine(ViewedStepDto step, PositionDto? exit, EpisodeMap? map = null) =>
        $"Step {Format.Count(step.Number)} · Turn {Format.Count(step.Turn)} · {GetActor(step.Actor, map)}: {GetAction(step, exit)}";

    /// <summary>The whole line, for when the list is too narrow, and its probabilities with the names of the actions.</summary>
    public static string GetTooltip(JournalLine line) => line.Move switch
    {
        null => line.Text,
        { Probabilities: { } probabilities } => $"{line.Text}\nProbabilities: {MoveShares.GetText(MoveShares.Get(probabilities))}",
        _ => $"{line.Text}\nProbabilities: no data",
    };

    /// <summary><c>Hero</c> or <c>Enemy 2</c>. Without enemies there is only one actor: <c>Actor 1</c>.</summary>
    public static string GetActor(int actor, EpisodeMap? map) =>
        map is not { HasEnemies: true } ? $"Actor {actor}"
        : map.GetEnemyNumber(actor) is { } number ? $"Enemy {number}"
        : "Hero";

    /// <summary>The last line: how the episode ended. A TraceId is not in it.</summary>
    /// <param name="end">How it ended.</param>
    /// <param name="steps">All steps of the episode.</param>
    public static string GetEnd(EpisodeEnd end, int steps) => end switch
    {
        { Failure: { } failure } =>
            $"Failed at step {Format.Count(failure.Step)}: {ErrorTexts.Get(failure.Code)} ({failure.Code})",
        { Outcome: null } => $"Stopped after {GetSteps(end.HeroSteps, steps)}",
        { Outcome: EpisodeOutcomes.ExitReached } => $"Exit reached in {GetLength(end, steps)}",
        { Outcome: EpisodeOutcomes.TurnLimitReached } => $"Turn limit reached after {GetLength(end, steps)}",
        { Outcome: EpisodeOutcomes.Caught } =>
            $"{(end.CaughtBy is { } enemy ? $"Caught by enemy {enemy}" : "Caught")} after {GetLength(end, steps)}",
        _ => $"{end.Outcome} after {GetLength(end, steps)}",
    };

    /// <summary>(2,3)</summary>
    public static string GetCell(PositionDto cell) => $"({cell.X},{cell.Y})";

    /// <summary>1 step, 1,234 steps</summary>
    /// <param name="count">How many.</param>
    /// <param name="what">The word for one.</param>
    public static string GetCount(int count, string what) => $"{Format.Count(count)} {what}{(count == 1 ? "" : "s")}";

    /// <summary><c>15 steps</c>, or <c>1 step of the hero, 3 of all actors</c> when others have acted too.</summary>
    /// <param name="hero">Null when they are not known.</param>
    /// <param name="all">The steps of all actors.</param>
    public static string GetSteps(int? hero, int all) =>
        hero is { } steps && steps != all
            ? $"{GetCount(steps, "step")} of the hero, {Format.Count(all)} of all actors"
            : GetCount(all, "step");

    private static string GetLength(EpisodeEnd end, int steps) =>
        $"{GetCount(end.Turns, "turn")}, {GetSteps(end.HeroSteps, steps)}";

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
