using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Contracts;

public interface IListSeriesFigures
{
    /// <summary>
    /// Returns a page of the completed series with their figures, the highest id first. The results of a completed series do
    /// not change, so the figures fit the page.
    /// </summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<SeriesFiguresList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken);
}
