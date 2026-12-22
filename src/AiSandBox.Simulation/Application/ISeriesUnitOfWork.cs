using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// One transaction on the series: load, change through the domain, save once. Every method throws
/// <see cref="DatabaseLostException"/> when the database fails, also when a loaded series was changed by somebody else
/// before <see cref="SaveAsync"/>. After an exception the unit is only disposed. Not for several threads.
/// </summary>
internal interface ISeriesUnitOfWork : IAsyncDisposable
{
    Task<Series?> FindAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// The queued series with the lowest queue position, then the lowest id. Does not look whether another one holds the
    /// queue.
    /// </summary>
    Task<Series?> FindNextQueuedAsync(CancellationToken cancellationToken);

    /// <summary>All series in one of the states, in the order of the queue: by position, then by id.</summary>
    Task<IReadOnlyList<Series>> GetByStatesAsync(
        IReadOnlyCollection<SeriesState> states,
        CancellationToken cancellationToken);

    /// <summary>The position behind all saved series, whatever their state is.</summary>
    Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken);

    /// <summary>The numbers of the episodes that have a saved result, in no particular order.</summary>
    Task<IReadOnlyList<int>> GetSavedEpisodeNumbersAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The series has its id after <see cref="SaveAsync"/>.</summary>
    void Add(Series series);

    /// <summary>Deletes the series and, with it, all its results.</summary>
    void Remove(Series series);

    void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results);

    /// <summary>Saves all changes of this unit in one transaction. Called at most once.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}
