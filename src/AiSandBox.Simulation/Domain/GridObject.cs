using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>Base of everything that is in a cell of the grid.</summary>
internal abstract class GridObject(int id, Position position)
{
    public int Id { get; } = id;

    public Position Position { get; protected set; } = position;

    public abstract GridObjectKind Kind { get; }

    /// <summary>It can be seen through.</summary>
    public abstract bool Transparent { get; }

    /// <summary>
    /// Another object can enter its cell. For actors it is only what is shown of them; the rule is in <see cref="World"/>.
    /// </summary>
    public abstract bool Passable { get; }

    public static GridObject Create(GridObjectState state) => state.Kind switch
    {
        GridObjectKind.Block => new Block(state.Id, state.Position),
        GridObjectKind.Exit => new Exit(state.Id, state.Position),
        GridObjectKind.Actor => new Actor(state.Id, ActorSide.Hero, state.Position),
        GridObjectKind.Enemy => new Actor(state.Id, ActorSide.Enemy, state.Position),
        _ => throw new ArgumentOutOfRangeException(nameof(state), state.Kind, "Unknown kind of grid object."),
    };

    public VisibleObject ToVisibleObject() => new(Kind, Transparent, Passable, this is Actor ? new ActorId(Id) : null);
}
