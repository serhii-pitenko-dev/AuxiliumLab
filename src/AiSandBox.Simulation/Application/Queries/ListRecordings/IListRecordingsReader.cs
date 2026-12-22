using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListRecordings;

internal interface IListRecordingsReader
{
    /// <summary>Null when there is no such series. Everything is from the same moment. Does not read the bodies.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<RecordingList?> ListRecordingsAsync(long seriesId, int skip, int take, CancellationToken cancellationToken);
}
