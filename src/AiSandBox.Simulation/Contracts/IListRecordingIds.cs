namespace AiSandBox.Simulation.Contracts;

public interface IListRecordingIds
{
    /// <summary>Returns the numbers of all recorded episodes of a series, as they are at one moment, in their order.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<int>> ExecuteAsync(long seriesId, CancellationToken cancellationToken);
}
