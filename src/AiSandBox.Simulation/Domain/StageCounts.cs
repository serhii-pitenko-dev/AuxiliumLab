namespace AiSandBox.Simulation.Domain;

/// <summary>What a stage has played until now.</summary>
/// <param name="Episodes">All ended ones.</param>
/// <param name="LatestEpisodes">The last ended ones that the figures of the stage are calculated from.</param>
/// <param name="LatestWon">How many of them have reached the exit.</param>
/// <param name="LatestWonSteps">The steps of these won ones together.</param>
internal readonly record struct StageCounts(long Episodes, int LatestEpisodes, int LatestWon, long LatestWonSteps);
