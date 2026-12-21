using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>What the move actions mean on the grid.</summary>
internal static class Movement
{
    public static Position Target(Position position, ActorAction move) => move switch
    {
        ActorAction.Up => position with { Y = position.Y + 1 },
        ActorAction.Down => position with { Y = position.Y - 1 },
        ActorAction.Left => position with { X = position.X - 1 },
        ActorAction.Right => position with { X = position.X + 1 },
        _ => throw new ArgumentOutOfRangeException(nameof(move), move, "Not a move."),
    };
}
