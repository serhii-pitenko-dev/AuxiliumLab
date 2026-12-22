using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListRecordings;

internal sealed class ListRecordingsHandler(IListRecordingsReader reader, SeriesDatabase database) : IListRecordings
{
    public async Task<RecordingList> ExecuteAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken) =>
        await database.ReadAsync(token => reader.ListRecordingsAsync(seriesId, skip, take, token), cancellationToken)
            ?? throw new SeriesNotFoundException(seriesId);
}
