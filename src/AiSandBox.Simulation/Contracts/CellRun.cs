namespace AiSandBox.Simulation.Contracts;

/// <summary>Neighboring cells of one row: from (<see cref="From"/>, Y) to (<see cref="To"/>, Y), both included.</summary>
public readonly record struct CellRun(int Y, int From, int To);
