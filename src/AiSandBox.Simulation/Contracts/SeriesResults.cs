namespace AiSandBox.Simulation.Contracts;

/// <summary>What the figures of a series are calculated from. Everything is from the same moment.</summary>
/// <param name="ReadyMap">
/// The map of all episodes. Null when the maps are generated, and when the saved ready map cannot be read.
/// </param>
/// <param name="Outcomes">One for every outcome that a saved result has, in no promised order.</param>
public sealed record SeriesResults(
    SeriesProgress Progress,
    WorldState? ReadyMap,
    IReadOnlyList<OutcomeTotals> Outcomes);
