namespace AiSandBox.Simulation.Contracts;

public interface IListSeries
{
    /// <summary>Returns a page of the series, the highest id first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<SeriesProgress>> ExecuteAsync(int skip, int take, CancellationToken cancellationToken);
}
