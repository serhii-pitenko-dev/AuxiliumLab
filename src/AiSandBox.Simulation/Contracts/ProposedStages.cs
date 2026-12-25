namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The stages that Host proposes for a training on a map, and the defaults of a single stage. The only calculation of both.
/// All sizes and speeds must be within <see cref="TrainingLimits"/> and <see cref="EpisodeLimits"/>.
/// </summary>
public static class ProposedStages
{
    public const int DefaultEpisodes = 10_000;

    private const int MaxStages = 4;

    /// <summary>There is one stage for so many cells of the longer side.</summary>
    private const int CellsPerStage = 10;

    private const int TurnsPerCell = 20;

    /// <summary>1 to 4 stages, each on a larger map of about the same shape. The last one has the given map.</summary>
    public static IReadOnlyList<TrainingStageSettings> Create(int width, int height, int actorSpeed)
    {
        var count = Math.Min(Math.Max(width, height) / CellsPerStage, MaxStages);
        return [.. Enumerable.Range(1, count).Select(number => CreateStage(number, count, width, height, actorSpeed))];
    }

    /// <summary>In proportion to the longer side, but an episode never gets more steps than are possible.</summary>
    public static int GetDefaultTurns(int width, int height, int actorSpeed) =>
        Math.Min(TurnsPerCell * Math.Max(width, height), TrainingLimits.MaxEpisodeSteps / actorSpeed);

    private static TrainingStageSettings CreateStage(int number, int count, int mapWidth, int mapHeight, int actorSpeed)
    {
        var width = Math.Max(TrainingLimits.MinWidth, GetPart(mapWidth, number, count));
        var height = Math.Max(TrainingLimits.MinHeight, GetPart(mapHeight, number, count));
        return new TrainingStageSettings(width, height, DefaultEpisodes, GetDefaultTurns(width, height, actorSpeed));
    }

    /// <summary>side x number / count, a half rounded up, in whole numbers.</summary>
    private static int GetPart(int side, int number, int count) => ((2 * side * number) + count) / (2 * count);
}
