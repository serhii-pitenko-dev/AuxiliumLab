namespace AiSandBox.Simulation.Contracts;

/// <summary>A part of the steps of an episode.</summary>
/// <param name="Items">By number, without a gap.</param>
/// <param name="Total">The number of steps that exist now.</param>
public sealed record StepPage(IReadOnlyList<ViewedStep> Items, int Total);
