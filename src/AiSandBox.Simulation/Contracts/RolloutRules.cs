namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// How the size of a rollout and the number of games of a stage follow from the longest possible episode (spec 0013,
/// requirement 5). In a training with enemies they are fixed (spec 0014, requirement 18).
/// </summary>
public static class RolloutRules
{
    /// <summary>The steps of a game in a rollout are at least this many longest episodes.</summary>
    public const int EpisodesPerGame = 3;

    public const int MinStepsPerGame = 2048;

    /// <summary>The steps of all games in a rollout, unless a single game has more.</summary>
    public const int Steps = 16_384;

    public const int MinGames = 1;
    public const int MaxGames = 8;

    /// <summary>The games of every stage of a training with enemies, also of those without them.</summary>
    public const int GamesWithEnemies = 8;

    /// <summary>In a training with enemies a side learns from at least so many completed decisions.</summary>
    public const int DecisionsWithEnemies = 8192;

    /// <summary>
    /// In a training with enemies a side learns once more at the end of a stage from at least so many completed decisions. Fewer
    /// are dropped.
    /// </summary>
    public const int MinLastDecisionsWithEnemies = 256;
}
