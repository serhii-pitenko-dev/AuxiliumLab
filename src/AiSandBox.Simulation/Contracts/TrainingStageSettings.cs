namespace AiSandBox.Simulation.Contracts;

/// <param name="Side">Of the square map.</param>
/// <param name="Episodes">100 to 1,000,000. The stage ends with the rollout that reaches this number.</param>
/// <param name="MaxTurns">1 to 10,000; turns x speed at most <see cref="TrainingLimits.MaxEpisodeSteps"/>.</param>
public sealed record TrainingStageSettings(int Side, int Episodes, int MaxTurns)
{
    public const int DefaultEpisodes = 10_000;

    /// <summary>The default of the maximum turns is this many times the side.</summary>
    public const int DefaultTurnsPerSide = 20;

    /// <summary>One stage for every side up to the largest map, with the defaults.</summary>
    public static IReadOnlyList<TrainingStageSettings> CreateDefaults(int largestMap) =>
    [
        .. Enumerable.Range(1, Math.Max(0, largestMap / TrainingLimits.SideStep))
            .Select(number => number * TrainingLimits.SideStep)
            .Select(side => new TrainingStageSettings(side, DefaultEpisodes, DefaultTurnsPerSide * side)),
    ];
}
