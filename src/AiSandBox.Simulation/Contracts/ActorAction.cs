namespace AiSandBox.Simulation.Contracts;

/// <summary>What an actor does in one step. A move goes one cell; up increases Y.</summary>
public enum ActorAction
{
    Up = 1,
    Down = 2,
    Left = 3,
    Right = 4,

    /// <summary>Uses one step and ends the turn.</summary>
    Stay = 5,

    UpLeft = 6,
    UpRight = 7,
    DownLeft = 8,
    DownRight = 9,
}
