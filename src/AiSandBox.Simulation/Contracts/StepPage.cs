namespace AiSandBox.Simulation.Contracts;

/// <summary>A part of the steps of an episode.</summary>
/// <param name="Items">By number, without a gap unless only the steps of one actor were asked for.</param>
/// <param name="Total">The number of steps of all actors that exist now, whatever was asked for.</param>
public sealed record StepPage(IReadOnlyList<ViewedStep> Items, int Total);
