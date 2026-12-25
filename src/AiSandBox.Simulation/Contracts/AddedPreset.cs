namespace AiSandBox.Simulation.Contracts;

/// <summary>The preset that a save has created, with what the request did not have to say.</summary>
/// <param name="VisionRadius">The given one, or that of the model.</param>
/// <param name="ModelName">Null without a model.</param>
public sealed record AddedPreset(long Id, int VisionRadius, string? ModelName);
