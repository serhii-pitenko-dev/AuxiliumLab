using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The stages that Host proposes for a training on a map, and the defaults of a single stage. The only calculation of both.
/// All sizes and settings must be within <see cref="TrainingLimits"/> and <see cref="EpisodeLimits"/>. Of the settings only who
/// learns, the speeds, the block share and the number and distance of the enemies count.
/// </summary>
public static class ProposedStages
{
    /// <summary>
    /// The smallest size of a map for which stages are proposed, and of every proposed stage. Smaller stages are only set by a user.
    /// </summary>
    public const int MinWidth = 10;

    public const int MinHeight = 10;

    public const int DefaultEpisodes = 10_000;

    /// <summary>When only the enemies learn: their episodes are short and give few decisions.</summary>
    public const int DefaultEpisodesOfEnemies = 30_000;

    private const int MaxStages = 4;

    /// <summary>There is one stage for so many cells of the longer side.</summary>
    private const int CellsPerStage = 10;

    private const int TurnsPerCell = 20;

    /// <summary>Of the first stage, in which the hero learns to reach the exit before there are enemies.</summary>
    private const int EpisodesWithoutEnemies = 3000;

    /// <summary>
    /// 1 to 4 stages, each on a larger map of about the same shape. The last one has the given map. With enemies those that are
    /// too narrow for their distance or have no room for their number are left out; when only the hero learns, there is a small
    /// stage without enemies before them.
    /// </summary>
    /// <param name="width">At least <see cref="MinWidth"/>.</param>
    /// <param name="height">At least <see cref="MinHeight"/>.</param>
    /// <param name="settings">Of the training.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// The map itself is too narrow for the distance of the enemies, or has no room for their number.
    /// </exception>
    public static IReadOnlyList<TrainingStageSettings> Create(int width, int height, TrainingSettings settings)
    {
        var withEnemies = settings.HasEnemies;
        if (withEnemies && settings.Enemies.Distance >= width)
        {
            throw new InvalidEpisodeSetupException(
                $"{nameof(TrainingSettings.Enemies)}.{nameof(TrainingEnemySettings.Distance)}",
                $"Enemies.Distance is {settings.Enemies.Distance}, but must be smaller than the width of the map, which is {width}.");
        }

        if (withEnemies && GetLimit(width, height, settings) is var limit && GetCount(width, height, settings) is var number
            && number > limit)
        {
            var setting = $"{nameof(TrainingSettings.Enemies)}."
                + (settings.Enemies.Amount.Way == EnemyWay.FixedNumber ? nameof(TrainingEnemySettings.Count) : "Value");
            throw new InvalidEpisodeSetupException(
                setting,
                FormattableString.Invariant(
                    $"{setting} gives {number} enemies on the largest map with {width}x{height}, but at most {limit} are possible. ")
                + FormattableString.Invariant(
                    $"The largest value there is {settings.Enemies.Amount.GetLargestValue(width, height, limit):0.##}."));
        }

        var count = Math.Min(Math.Max(width, height) / CellsPerStage, MaxStages);
        var stages = Enumerable.Range(1, count)
            .Select(number => CreateStage(
                Math.Max(MinWidth, GetPart(width, number, count)),
                Math.Max(MinHeight, GetPart(height, number, count)),
                GetDefaultEpisodes(settings.Learns),
                settings,
                withEnemies))
            .Where(stage => !withEnemies
                || (stage.Width > settings.Enemies.Distance
                    && GetCount(stage.Width, stage.Height, settings) <= GetLimit(stage.Width, stage.Height, settings)));
        return withEnemies && settings.Learns == LearningMode.Hero
            ?
            [
                CreateStage(MinWidth, MinHeight, EpisodesWithoutEnemies, settings, withEnemies: false),
                .. stages,
            ]
            : [.. stages];
    }

    public static int GetDefaultEpisodes(LearningMode learns) =>
        learns == LearningMode.Enemies ? DefaultEpisodesOfEnemies : DefaultEpisodes;

    /// <summary>In proportion to the longer side, but an episode never gets more steps than are possible.</summary>
    /// <param name="width">Of the stage, as the height and the two at the end.</param>
    /// <param name="height">See above.</param>
    /// <param name="settings">Of the training.</param>
    /// <param name="withEnemies">See above.</param>
    /// <param name="givenCount">See <see cref="TrainingStageSettings.EnemyCount"/>.</param>
    public static int GetDefaultTurns(
        int width, int height, TrainingSettings settings, bool withEnemies, int? givenCount)
    {
        var turns = TurnsPerCell * Math.Max(width, height);
        foreach (var side in settings.Learns.GetSides())
        {
            turns = Math.Min(turns, TrainingLimits.MaxEpisodeSteps / settings.GetSpeed(side));
        }

        return Math.Min(turns, EpisodeLimits.MaxEpisodeSteps / settings.GetStepsPerTurn(width, height, withEnemies, givenCount));
    }

    /// <summary>A proposal knows no numbers given by a user.</summary>
    private static int GetCount(int width, int height, TrainingSettings settings) =>
        settings.GetEnemyCount(width, height, withEnemies: true, givenCount: null);

    private static int GetLimit(int width, int height, TrainingSettings settings) =>
        EnemyAmount.GetLimit(width, height, settings.Enemies.Distance, settings.BlockSharePercent);

    private static TrainingStageSettings CreateStage(
        int width, int height, int episodes, TrainingSettings settings, bool withEnemies) =>
        new(width, height, episodes, GetDefaultTurns(width, height, settings, withEnemies, givenCount: null), withEnemies);

    /// <summary>side x number / count, a half rounded up, in whole numbers.</summary>
    private static int GetPart(int side, int number, int count) => ((2 * side * number) + count) / (2 * count);
}
