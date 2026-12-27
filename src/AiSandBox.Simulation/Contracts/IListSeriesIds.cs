namespace AiSandBox.Simulation.Contracts;

public interface IListSeriesIds
{
    /// <summary>Returns all series that meet the filter, as they are at one moment, the highest id first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<ListedSeries>> ExecuteAsync(SeriesFilter filter, CancellationToken cancellationToken);
}
