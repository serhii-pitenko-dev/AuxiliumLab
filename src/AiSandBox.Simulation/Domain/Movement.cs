using System.Collections.Immutable;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>What the move actions mean on the grid.</summary>
internal static class Movement
{
    /// <summary>Without the diagonal moves.</summary>
    public static readonly ImmutableArray<ActorAction> Straight =
        [ActorAction.Up, ActorAction.Down, ActorAction.Left, ActorAction.Right];

    public static readonly ImmutableArray<ActorAction> All =
        [.. Straight, ActorAction.UpLeft, ActorAction.UpRight, ActorAction.DownLeft, ActorAction.DownRight];

    public static Position Target(Position position, ActorAction move) => move switch
    {
        ActorAction.Up => position with { Y = position.Y + 1 },
        ActorAction.Down => position with { Y = position.Y - 1 },
        ActorAction.Left => position with { X = position.X - 1 },
        ActorAction.Right => position with { X = position.X + 1 },
        ActorAction.UpLeft => new Position(position.X - 1, position.Y + 1),
        ActorAction.UpRight => new Position(position.X + 1, position.Y + 1),
        ActorAction.DownLeft => new Position(position.X - 1, position.Y - 1),
        ActorAction.DownRight => new Position(position.X + 1, position.Y - 1),
        _ => throw new ArgumentOutOfRangeException(nameof(move), move, "Not a move."),
    };
}
