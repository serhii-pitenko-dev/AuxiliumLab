using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListRecordingIds;

internal sealed class ListRecordingIdsHandler(IListRecordingIdsReader reader, SeriesDatabase database) : IListRecordingIds
{
    public async Task<IReadOnlyList<int>> ExecuteAsync(long seriesId, CancellationToken cancellationToken) =>
        await database.ReadAsync(token => reader.ListRecordingIdsAsync(seriesId, token), cancellationToken)
            ?? throw new SeriesNotFoundException(seriesId);
}
