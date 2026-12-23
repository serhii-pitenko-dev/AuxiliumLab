namespace AiSandBox.Simulation.Contracts;

/// <summary>The limits of the presets, each value included.</summary>
public static class PresetLimits
{
    public const int MinNameLength = 1;
    public const int MaxNameLength = 50;

    /// <summary>The last preset cannot be deleted.</summary>
    public const int MinPresets = 1;

    public const int MaxPresets = 100;
}
