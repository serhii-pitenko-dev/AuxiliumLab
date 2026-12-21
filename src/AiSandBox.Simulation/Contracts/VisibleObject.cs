namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// An object in a visible cell. <see cref="Transparent"/>: it can be seen through. <see cref="Passable"/>: another object
/// can enter its cell.
/// </summary>
public readonly record struct VisibleObject(GridObjectKind Kind, bool Transparent, bool Passable);
