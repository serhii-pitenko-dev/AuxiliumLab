namespace AiSandBox.Simulation.Contracts;

/// <summary>The preset that a save has created, with what the request did not have to say.</summary>
/// <param name="Settings">
/// As they are saved: with the vision radius of the model, and without enemies with the defaults of their other settings.
/// </param>
/// <param name="ModelName">Null without a model.</param>
public sealed record AddedPreset(long Id, PresetSettings Settings, string? ModelName);
