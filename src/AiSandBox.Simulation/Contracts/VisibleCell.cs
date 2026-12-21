using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public readonly record struct VisibleCell(Position Position, IReadOnlyList<VisibleObject> Objects);
