using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListRecordingIds;

internal interface IListRecordingIdsReader
{
    /// <summary>Null when there is no such series. One statement, so everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<int>?> ListRecordingIdsAsync(long seriesId, CancellationToken cancellationToken);
}
