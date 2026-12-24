using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Tests.Shared;

/// <summary>One step of <see cref="EveryMove"/>.</summary>
/// <param name="Action">What the brain decides.</param>
/// <param name="Name">The action in a recording and in the API.</param>
/// <param name="Result">In a recording and in the API.</param>
/// <param name="X">The cell of the actor after the step.</param>
/// <param name="Y">The cell of the actor after the step.</param>
internal sealed record EveryMoveStep(ActorAction Action, string Name, string Result, int X, int Y);

/// <summary>
/// An episode with a stay and with each of the eight moves both moved and blocked (feature 0011), written by hand. Its map
/// has 4x2 cells without blocks, with the actor in (0, 0) and the exit in (3, 1).
/// </summary>
internal static class EveryMove
{
    public const int Width = 4;
    public const int Height = 2;
    public const int Blocked = 9;

    public static readonly EveryMoveStep[] Steps =
    [
        new(ActorAction.Down, "down", "blocked", 0, 0),
        new(ActorAction.Left, "left", "blocked", 0, 0),
        new(ActorAction.DownLeft, "down-left", "blocked", 0, 0),
        new(ActorAction.UpLeft, "up-left", "blocked", 0, 0),
        new(ActorAction.DownRight, "down-right", "blocked", 0, 0),
        new(ActorAction.UpRight, "up-right", "moved", 1, 1),
        new(ActorAction.UpRight, "up-right", "blocked", 1, 1),
        new(ActorAction.Up, "up", "blocked", 1, 1),
        new(ActorAction.DownRight, "down-right", "moved", 2, 0),
        new(ActorAction.UpLeft, "up-left", "moved", 1, 1),
        new(ActorAction.DownLeft, "down-left", "moved", 0, 0),
        new(ActorAction.Right, "right", "moved", 1, 0),
        new(ActorAction.Left, "left", "moved", 0, 0),
        new(ActorAction.Up, "up", "moved", 0, 1),
        new(ActorAction.Down, "down", "moved", 0, 0),
        new(ActorAction.Stay, "stay", "stayed", 0, 0),
        new(ActorAction.Right, "right", "moved", 1, 0),
        new(ActorAction.DownRight, "down-right", "blocked", 1, 0),
        new(ActorAction.UpRight, "up-right", "moved", 2, 1),
        new(ActorAction.DownRight, "down-right", "moved", 3, 0),
        new(ActorAction.Right, "right", "blocked", 3, 0),
        new(ActorAction.Up, "up", "moved", 3, 1),
    ];

    /// <summary>The name of an action in a recording and in the API.</summary>
    public static string GetName(ActorAction action) => Steps.First(step => step.Action == action).Name;
}
