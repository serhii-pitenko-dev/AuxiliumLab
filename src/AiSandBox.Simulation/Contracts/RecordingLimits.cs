namespace AiSandBox.Simulation.Contracts;

/// <summary>The limits of <see cref="RecordingSettings"/>, each value included.</summary>
public static class RecordingLimits
{
    public const int MinSteps = 1;
    public const int MaxSteps = 100_000;
    public const int MinPath = 1;
    public const int MaxPath = 100_000;

    /// <summary>The most decimals of a path limit.</summary>
    public const int PathDecimals = 2;

    public const int MinMaximum = 1;
    public const int MaxMaximum = 1_000;
}
