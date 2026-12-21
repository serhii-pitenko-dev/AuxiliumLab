using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>A change in the world: the object is now at <see cref="Position"/>.</summary>
public readonly record struct ObjectMove(int ObjectId, Position Position);
