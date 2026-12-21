using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal sealed class Exit(int id, Position position) : GridObject(id, position)
{
    public override GridObjectKind Kind => GridObjectKind.Exit;

    public override bool Transparent => true;

    public override bool Passable => true;
}
