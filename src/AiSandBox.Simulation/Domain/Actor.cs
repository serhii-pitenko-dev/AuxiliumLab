using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal sealed class Actor(int id, Position position) : GridObject(id, position)
{
    public override GridObjectKind Kind => GridObjectKind.Actor;

    public override bool Transparent => true;

    public override bool Passable => false;

    public void MoveTo(Position position) => Position = position;
}
