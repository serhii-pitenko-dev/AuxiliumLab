using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>What a stage has played until now.</summary>
/// <param name="Episodes">All ended ones.</param>
/// <param name="LatestEpisodes">The last ended ones that the figures of the stage are calculated from.</param>
/// <param name="LatestWon">In how many of them the hero has reached the exit.</param>
/// <param name="LatestWonSteps">The steps of the hero in these won ones together.</param>
/// <param name="LatestCaught">In how many of the last ones the hero was caught.</param>
internal readonly record struct StageCounts(
    long Episodes, int LatestEpisodes, int LatestWon, long LatestWonSteps, int LatestCaught = 0)
{
    /// <summary>The steps of the hero in the last ones. Null when they were not counted.</summary>
    public long? LatestSteps { get; init; }

    /// <summary>Of the last ones. Null when they were not counted.</summary>
    public CollisionSums? LatestCollisions { get; init; }

    /// <summary>
    /// In how many of all ended ones the first state had fewer enemies than the number of the stage. Null without enemies.
    /// </summary>
    public long? GamesWithFewerEnemies { get; init; }

    /// <summary>How many of the last ones were a success of the side.</summary>
    public int GetLatestSuccess(ActorSide side) => side == ActorSide.Hero ? LatestWon : LatestCaught;
}
