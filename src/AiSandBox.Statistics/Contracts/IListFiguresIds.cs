using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Contracts;

public interface IListFiguresIds
{
    /// <summary>
    /// Returns all series that <see cref="IListSeriesFigures"/> has on its pages, as they are at one moment, the highest id
    /// first. Calculates no figures.
    /// </summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<ListedSeries>> ExecuteAsync(CancellationToken cancellationToken);
}
