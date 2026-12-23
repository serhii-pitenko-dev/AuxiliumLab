using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>
/// Owns its context: one context is one unit of work, one <c>SaveChanges</c> is one transaction. A lock needs a transaction
/// that begins earlier.
/// </summary>
internal sealed class SeriesUnitOfWork(SimulationDbContext context) : ISeriesUnitOfWork
{
    /// <summary>
    /// Conflicts with itself and with every change of a row, not with reading. Not SHARE: two transactions could both have
    /// it and then wait for each other.
    /// </summary>
    private const string LockPresets =
        $"LOCK TABLE {SimulationDbContext.Schema}.{SavedPresetMapping.Table} IN SHARE ROW EXCLUSIVE MODE";

    /// <summary>Null when <c>SaveChanges</c> makes its own.</summary>
    private IDbContextTransaction? transaction;

    public Task<Series?> FindAsync(long id, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.Series.SingleOrDefaultAsync(series => series.Id == id, cancellationToken));

    public Task<Series?> FindByRequestKeyAsync(string requestKey, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.Series.SingleOrDefaultAsync(series => series.RequestKey == requestKey, cancellationToken));

    public Task<IReadOnlyList<Series>> GetByStatesAsync(
        IReadOnlyCollection<SeriesState> states,
        CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync<IReadOnlyList<Series>>(
            async () => await context.Series
                .Where(series => states.Contains(series.State))
                .OrderBy(series => series.QueuePosition)
                .ThenBy(series => series.Id)
                .ToListAsync(cancellationToken));

    public Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            async () => (await context.Series.MaxAsync(series => (long?)series.QueuePosition, cancellationToken) ?? 0) + 1);

    public Task<IReadOnlyList<int>> GetSavedEpisodeNumbersAsync(long seriesId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync<IReadOnlyList<int>>(
            async () => await context.EpisodeResults
                .Where(result => result.SeriesId == seriesId)
                .Select(result => result.Number)
                .ToListAsync(cancellationToken));

    public Task<SavedReadyMap?> FindReadyMapAsync(long seriesId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.ReadyMaps.AsNoTracking().SingleOrDefaultAsync(map => map.SeriesId == seriesId, cancellationToken));

    public Task<SavedRecording?> FindRecordingAsync(long seriesId, int number, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.Recordings.AsNoTracking().SingleOrDefaultAsync(
            recording => recording.SeriesId == seriesId && recording.Number == number, cancellationToken));

    public Task<int> CountRecordingsAsync(long seriesId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.Recordings.CountAsync(recording => recording.SeriesId == seriesId, cancellationToken));

    public void Add(Series series) => context.Series.Add(series);

    public void AddReadyMap(SavedReadyMap readyMap) => context.ReadyMaps.Add(readyMap);

    public void Remove(Series series) => context.Series.Remove(series);

    public void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results) => context.EpisodeResults.AddRange(results);

    public void AddRecordings(IReadOnlyCollection<SavedRecording> recordings) => context.Recordings.AddRange(recordings);

    public Task<int> RemoveRecordingsAsync(long seriesId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            var numbers = await context.Recordings
                .Where(recording => recording.SeriesId == seriesId)
                .Select(recording => recording.Number)
                .ToListAsync(cancellationToken);

            // A deletion needs only the key, so the other values are not read. Not ExecuteDelete: it would delete at once,
            // outside of the transaction of SaveAsync.
            context.Recordings.RemoveRange(numbers.Select(number => new SavedRecording(seriesId, number, 0, default, [])));
            return numbers.Count;
        });

    public Task<PresetList> LockPresetsAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlRawAsync(LockPresets, cancellationToken);
            return new PresetList(await context.Presets.ToListAsync(cancellationToken));
        });

    public void Add(SavedPreset preset) => context.Presets.Add(preset);

    public void Remove(SavedPreset preset) => context.Presets.Remove(preset);

    public Task SaveAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardSaveAsync(async () =>
        {
            var saved = await context.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return saved;
        });

    /// <summary>A transaction that was not committed is rolled back.</summary>
    public async ValueTask DisposeAsync()
    {
        if (transaction is not null)
        {
            await transaction.DisposeAsync();
        }

        await context.DisposeAsync();
    }
}
