using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The hero or an enemy. Which cells it can enter: <see cref="World"/>.</summary>
internal sealed class Actor(int id, ActorSide side, Position position) : GridObject(id, position)
{
    public ActorSide Side => side;

    public override GridObjectKind Kind => side == ActorSide.Hero ? GridObjectKind.Actor : GridObjectKind.Enemy;

    public override bool Transparent => true;

    public override bool Passable => false;

    public void MoveTo(Position position) => Position = position;
}
