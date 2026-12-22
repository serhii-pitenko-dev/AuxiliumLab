using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetSeriesResults;

internal interface IGetSeriesResultsReader
{
    /// <summary>Null when there is no such series. Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedSeriesResults?> FindResultsAsync(long seriesId, CancellationToken cancellationToken);
}

/// <param name="ReadyMap">Null when the series has no saved ready map.</param>
internal sealed record SavedSeriesResults(
    SavedSeries Series,
    SavedBody? ReadyMap,
    IReadOnlyList<OutcomeTotals> Outcomes);
