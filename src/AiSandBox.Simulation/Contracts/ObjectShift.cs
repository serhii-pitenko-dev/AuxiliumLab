using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>An object that a step has moved, with its position before and after the step.</summary>
public readonly record struct ObjectShift(int ObjectId, Position From, Position To);
