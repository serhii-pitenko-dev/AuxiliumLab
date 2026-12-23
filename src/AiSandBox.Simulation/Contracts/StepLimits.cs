namespace AiSandBox.Simulation.Contracts;

/// <summary>The limits of reading the steps of a recording or a live run in pieces, each value included.</summary>
public static class StepLimits
{
    /// <summary>The number of the first step.</summary>
    public const int MinFrom = 1;

    public const int MinTake = 1;

    /// <summary>The most steps of one answer.</summary>
    public const int MaxTake = 100;
}
