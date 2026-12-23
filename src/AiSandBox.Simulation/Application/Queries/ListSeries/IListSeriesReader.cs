using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeries;

internal interface IListSeriesReader
{
    /// <summary>The highest id first. Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedSeriesPage> ListAsync(int skip, int take, CancellationToken cancellationToken);
}

/// <param name="Total">The number of all series.</param>
internal sealed record SavedSeriesPage(IReadOnlyList<SavedSeries> Items, int Total);
