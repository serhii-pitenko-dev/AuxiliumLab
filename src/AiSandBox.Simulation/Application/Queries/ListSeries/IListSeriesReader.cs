using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeries;

internal interface IListSeriesReader
{
    /// <summary>The highest id first.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<SavedSeries>> ListAsync(int skip, int take, CancellationToken cancellationToken);
}
