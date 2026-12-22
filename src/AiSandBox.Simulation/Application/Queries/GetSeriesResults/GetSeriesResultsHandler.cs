using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetSeriesResults;

internal sealed class GetSeriesResultsHandler(IGetSeriesResultsReader reader, SeriesDatabase database)
    : IGetSeriesResults
{
    public async Task<SeriesResults> ExecuteAsync(long seriesId, CancellationToken cancellationToken)
    {
        var saved = await database.ReadAsync(token => reader.FindResultsAsync(seriesId, token), cancellationToken)
            ?? throw new SeriesNotFoundException(seriesId);
        return new SeriesResults(saved.Series.ToProgress(), ReadMap(saved.ReadyMap), saved.Outcomes);
    }

    /// <summary>The figures do not need the map, so a damaged one is missing and not an error.</summary>
    private static WorldState? ReadMap(SavedBody? map)
    {
        try
        {
            return map is null ? null : RecordingFormat.ReadReadyMap(map.FormatVersion, map.Json);
        }
        catch (RecordingUnreadableException)
        {
            return null;
        }
    }
}
