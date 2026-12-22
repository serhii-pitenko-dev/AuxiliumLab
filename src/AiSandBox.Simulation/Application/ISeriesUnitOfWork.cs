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
    /// All series in one of the states, in the order of the queue: by position, then by id. One statement, so all of them
    /// are seen at the same moment.
    /// </summary>
    Task<IReadOnlyList<Series>> GetByStatesAsync(
        IReadOnlyCollection<SeriesState> states,
        CancellationToken cancellationToken);

    /// <summary>The position behind all saved series, whatever their state is.</summary>
    Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken);

    /// <summary>The numbers of the episodes that have a saved result, in no particular order.</summary>
    Task<IReadOnlyList<int>> GetSavedEpisodeNumbersAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The saved ready map of a series, null when it has none.</summary>
    Task<SavedReadyMap?> FindReadyMapAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The saved recording of an episode, null when there is none.</summary>
    Task<SavedRecording?> FindRecordingAsync(long seriesId, int number, CancellationToken cancellationToken);

    /// <summary>The number of saved recordings.</summary>
    Task<int> CountRecordingsAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The series has its id after <see cref="SaveAsync"/>.</summary>
    void Add(Series series);

    /// <summary>The map of a series that is added in the same unit.</summary>
    void AddReadyMap(SavedReadyMap readyMap);

    /// <summary>Deletes the series and, with it, its ready map, all its results and all its recordings.</summary>
    void Remove(Series series);

    void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results);

    /// <summary>Recordings of results that are added in the same unit.</summary>
    void AddRecordings(IReadOnlyCollection<SavedRecording> recordings);

    /// <summary>
    /// Marks all saved recordings of a series for deletion and returns how many there are. They are deleted by
    /// <see cref="SaveAsync"/>. Does not read their bodies.
    /// </summary>
    Task<int> RemoveRecordingsAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>Saves all changes of this unit in one transaction. Called at most once.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}
