using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>Owns its context: one context is one unit of work, one <c>SaveChanges</c> is one transaction.</summary>
internal sealed class SeriesUnitOfWork(SimulationDbContext context) : ISeriesUnitOfWork
{
    public Task<Series?> FindAsync(long id, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.Series.SingleOrDefaultAsync(series => series.Id == id, cancellationToken));

    public Task<Series?> FindNextQueuedAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => context.Series
                .Where(series => series.State == SeriesState.Queued)
                .OrderBy(series => series.QueuePosition)
                .ThenBy(series => series.Id)
                .FirstOrDefaultAsync(cancellationToken));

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

    public void Add(Series series) => context.Series.Add(series);

    public void Remove(Series series) => context.Series.Remove(series);

    public void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results) => context.EpisodeResults.AddRange(results);

    public Task SaveAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.SaveChangesAsync(cancellationToken));

    public ValueTask DisposeAsync() => context.DisposeAsync();
}
