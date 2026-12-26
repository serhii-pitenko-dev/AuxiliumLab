namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// Saved episode settings that fill a form. They were within the limits when they were saved, which can have changed since.
/// </summary>
/// <param name="ModelName">The current name of its trained model. Null without one.</param>
/// <param name="EnemyModelName">That of the enemies.</param>
public sealed record Preset(
    long Id, string Name, PresetSettings Settings, string? ModelName = null, string? EnemyModelName = null);
