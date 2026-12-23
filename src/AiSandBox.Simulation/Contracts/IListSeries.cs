namespace AiSandBox.Simulation.Contracts;

public interface IListSeries
{
    /// <summary>Returns a page of the series that meet the filter, the highest id first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<SeriesList> ExecuteAsync(SeriesFilter filter, int skip, int take, CancellationToken cancellationToken);
}
