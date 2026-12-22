using System.Linq.Expressions;
using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesReader(
    IDbContextFactory<SimulationDbContext> contexts,
    IConfiguration configuration) : IGetSeriesReader, IListSeriesReader
{
    private static readonly Expression<Func<Series, SavedSeries>> Projection = series => new SavedSeries
    {
        Id = series.Id,
        State = series.State,
        Settings = series.Settings,
        Seed = series.Seed,
        RequestedThreads = series.RequestedThreads,
        UsedThreads = series.UsedThreads,
        Won = series.Won,
        Lost = series.Lost,
        Failed = series.Failed,
        RunningTime = series.RunningTime,
        LatestRunEpisodes = series.LatestRunEpisodes,
        LatestRunTime = series.LatestRunTime,
        Created = series.Created,
        FirstStarted = series.FirstStarted,
        Ended = series.Ended,
        FailureReason = series.FailureReason,
        LastErrorCode = series.LastErrorCode,
    };

    public Task<SavedSeries?> FindAsync(long id, CancellationToken cancellationToken) =>
        ReadAsync(saved => saved.Where(series => series.Id == id).Select(Projection).SingleOrDefaultAsync(cancellationToken));

    public Task<IReadOnlyList<SavedSeries>> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<SavedSeries>>(async saved => await saved
            .OrderByDescending(series => series.Id)
            .Skip(skip)
            .Take(take)
            .Select(Projection)
            .ToListAsync(cancellationToken));

    private Task<T> ReadAsync<T>(Func<IQueryable<Series>, Task<T>> read) => DatabaseErrors.GuardAsync(async () =>
    {
        // Before EF Core sees it: its exception for a malformed one could contain a part of the value.
        DatabaseErrors.CheckConnectionString(configuration.GetConnectionString(SimulationDbContext.ConnectionStringName));
        await using var context = contexts.CreateDbContext();
        return await read(context.Series.AsNoTracking());
    });
}
