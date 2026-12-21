using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal sealed class Block(int id, Position position) : GridObject(id, position)
{
    public override GridObjectKind Kind => GridObjectKind.Block;

    public override bool Transparent => false;

    public override bool Passable => false;
}
