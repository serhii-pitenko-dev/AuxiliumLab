namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// How the size of a rollout and the number of games of a stage follow from the longest possible episode (spec 0013,
/// requirement 5).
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
}
