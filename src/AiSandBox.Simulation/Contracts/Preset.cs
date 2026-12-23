namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// Saved episode settings that fill a form. They were within the limits when they were saved, which can have changed since.
/// </summary>
public sealed record Preset(long Id, string Name, PresetSettings Settings);
