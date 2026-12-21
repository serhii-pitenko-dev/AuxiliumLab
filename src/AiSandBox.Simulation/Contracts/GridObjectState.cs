using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public readonly record struct GridObjectState(GridObjectKind Kind, int Id, Position Position);
