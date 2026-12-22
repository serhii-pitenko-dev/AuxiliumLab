using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetSeries;

internal interface IGetSeriesReader
{
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedSeries?> FindAsync(long id, CancellationToken cancellationToken);
}
