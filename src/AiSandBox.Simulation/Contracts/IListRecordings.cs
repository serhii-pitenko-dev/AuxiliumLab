namespace AiSandBox.Simulation.Contracts;

public interface IListRecordings
{
    /// <summary>Returns a page of the recordings of a series, by episode number.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<RecordingList> ExecuteAsync(long seriesId, int skip, int take, CancellationToken cancellationToken);
}
