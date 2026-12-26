namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// An object in a visible cell. <see cref="Transparent"/>: it can be seen through. <see cref="Passable"/>: another object
/// can enter its cell. It is always false for an actor, although the hero and an enemy can enter the cell of each other:
/// brains decide by the <see cref="Kind"/>. <see cref="Id"/>: only of an actor.
/// </summary>
public readonly record struct VisibleObject(GridObjectKind Kind, bool Transparent, bool Passable, ActorId? Id = null);
