namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The stages that Host proposes for a training on a map, and the defaults of a single stage. The only calculation of both.
/// All sizes and settings must be within <see cref="TrainingLimits"/> and <see cref="EpisodeLimits"/>. Of the settings only who
/// learns, the speeds and the number and distance of the enemies count.
/// </summary>
public static class ProposedStages
{
    public const int DefaultEpisodes = 10_000;

    /// <summary>When only the enemies learn: their episodes are short and give few decisions.</summary>
    public const int DefaultEpisodesOfEnemies = 30_000;

    private const int MaxStages = 4;

    /// <summary>There is one stage for so many cells of the longer side.</summary>
    private const int CellsPerStage = 10;

    private const int TurnsPerCell = 20;

    /// <summary>Of the first stage, in which the hero learns to reach the exit before there are enemies.</summary>
    private const int EpisodesWithoutEnemies = 3000;

    /// <summary><see cref="Create(int, int, TrainingSettings)"/> for the hero without enemies.</summary>
    public static IReadOnlyList<TrainingStageSettings> Create(int width, int height, int actorSpeed) =>
        Create(width, height, new TrainingSettings { ActorSpeed = actorSpeed });

    /// <summary>
    /// 1 to 4 stages, each on a larger map of about the same shape. The last one has the given map. With enemies those that are
    /// too narrow for their distance are left out; when only the hero learns, there is a small stage without enemies before them.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">The map itself is too narrow for the distance of the enemies.</exception>
    public static IReadOnlyList<TrainingStageSettings> Create(int width, int height, TrainingSettings settings)
    {
        var withEnemies = settings.Enemies.Count > 0;
        if (withEnemies && settings.Enemies.Distance >= width)
        {
            throw new InvalidEpisodeSetupException(
                $"{nameof(TrainingSettings.Enemies)}.{nameof(TrainingEnemySettings.Distance)}",
                $"Enemies.Distance is {settings.Enemies.Distance}, but must be smaller than the width of the map, which is {width}.");
        }

        var count = Math.Min(Math.Max(width, height) / CellsPerStage, MaxStages);
        var stages = Enumerable.Range(1, count)
            .Select(number => CreateStage(
                Math.Max(TrainingLimits.MinWidth, GetPart(width, number, count)),
                Math.Max(TrainingLimits.MinHeight, GetPart(height, number, count)),
                GetDefaultEpisodes(settings.Learns),
                settings,
                withEnemies))
            .Where(stage => !withEnemies || stage.Width > settings.Enemies.Distance);
        return withEnemies && settings.Learns == LearningMode.Hero
            ?
            [
                CreateStage(
                    TrainingLimits.MinWidth, TrainingLimits.MinHeight, EpisodesWithoutEnemies, settings, withEnemies: false),
                .. stages,
            ]
            : [.. stages];
    }

    public static int GetDefaultEpisodes(LearningMode learns) =>
        learns == LearningMode.Enemies ? DefaultEpisodesOfEnemies : DefaultEpisodes;

    /// <summary><see cref="GetDefaultTurns(int, int, TrainingSettings, bool)"/> for the hero without enemies.</summary>
    public static int GetDefaultTurns(int width, int height, int actorSpeed) =>
        GetDefaultTurns(width, height, new TrainingSettings { ActorSpeed = actorSpeed }, withEnemies: false);

    /// <summary>In proportion to the longer side, but an episode never gets more steps than are possible.</summary>
    /// <param name="withEnemies">Of the stage.</param>
    public static int GetDefaultTurns(int width, int height, TrainingSettings settings, bool withEnemies)
    {
        var turns = TurnsPerCell * Math.Max(width, height);
        foreach (var side in settings.Learns.GetSides())
        {
            turns = Math.Min(turns, TrainingLimits.MaxEpisodeSteps / settings.GetSpeed(side));
        }

        return Math.Min(turns, EpisodeLimits.MaxEpisodeSteps / settings.GetStepsPerTurn(withEnemies));
    }

    private static TrainingStageSettings CreateStage(
        int width, int height, int episodes, TrainingSettings settings, bool withEnemies) =>
        new(width, height, episodes, GetDefaultTurns(width, height, settings, withEnemies), withEnemies);

    /// <summary>side x number / count, a half rounded up, in whole numbers.</summary>
    private static int GetPart(int side, int number, int count) => ((2 * side * number) + count) / (2 * count);
}
