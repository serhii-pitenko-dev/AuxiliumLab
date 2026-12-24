using System.Data;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetRecording;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.GetSeriesResults;
using AiSandBox.Simulation.Application.Queries.ListPresets;
using AiSandBox.Simulation.Application.Queries.ListRecordings;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesReader(
    IDbContextFactory<SimulationDbContext> contexts,
    IConfiguration configuration)
    : IGetSeriesReader, IListSeriesReader, IGetSeriesResultsReader, IListRecordingsReader, IGetRecordingReader,
        IListPresetsReader
{
    public Task<SavedSeries?> FindAsync(long id, CancellationToken cancellationToken) =>
        ReadAsync(context => FindSeriesAsync(context, id, cancellationToken));

    public Task<SavedSeriesPage> ListAsync(
        SeriesFilter filter, int skip, int take, CancellationToken cancellationToken) =>
        ReadSnapshotAsync(
            async context =>
            {
                var matching = Filter(context.Series, filter);
                return new SavedSeriesPage(
                    await Project(context, matching.OrderByDescending(series => series.Id).Skip(skip).Take(take))
                        .ToListAsync(cancellationToken),
                    await matching.CountAsync(cancellationToken));
            },
            cancellationToken);

    public Task<IReadOnlyList<Preset>> ListPresetsAsync(CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<Preset>>(async context => await context.Presets
            .OrderBy(preset => preset.NormalizedName)
            .Select(preset => new Preset(preset.Id, preset.Name, preset.Settings))
            .ToListAsync(cancellationToken));

    public Task<SavedSeriesResults?> FindResultsAsync(long seriesId, CancellationToken cancellationToken) =>
        ReadSnapshotAsync(
            async context =>
            {
                if (await FindSeriesAsync(context, seriesId, cancellationToken) is not { } series)
                {
                    return null;
                }

                var readyMap = await context.ReadyMaps
                    .Where(map => map.SeriesId == seriesId)
                    .Select(map => new SavedBody(map.FormatVersion, map.Body))
                    .SingleOrDefaultAsync(cancellationToken);
                return new SavedSeriesResults(
                    series, readyMap, await GetTotalsAsync(context, seriesId, cancellationToken));
            },
            cancellationToken);

    public Task<RecordingList?> ListRecordingsAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken) =>
        ReadSnapshotAsync(
            async context =>
            {
                if (await FindSeriesAsync(context, seriesId, cancellationToken) is not { } series)
                {
                    return null;
                }

                if (series.Recording is not { } settings)
                {
                    return new RecordingList([], 0, null, null);
                }

                var matching = await context.EpisodeResults
                    .Where(result => result.SeriesId == seriesId)
                    .CountAsync(RecordingFilter.ToExpression(settings), cancellationToken);
                var page = await GetRecorded(context, seriesId)
                    .OrderBy(item => item.Recording.Number)
                    .Skip(skip)
                    .Take(take)
                    .Select(item => new { item.Result, item.Recording.Saved })
                    .ToListAsync(cancellationToken);
                return new RecordingList(
                    [.. page.Select(item => ToSummary(item.Result, series.Seed, item.Saved))],
                    series.Recordings,
                    settings.Maximum,
                    matching);
            },
            cancellationToken);

    public Task<RecordingLookup?> FindRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken) =>
        ReadSnapshotAsync(
            async context =>
            {
                var played = await context.Series
                    .Where(series => series.Id == seriesId)
                    .Select(series => new { series.Seed, series.Settings.VisionRadius })
                    .SingleOrDefaultAsync(cancellationToken);
                if (played is null)
                {
                    return null;
                }

                var found = await GetRecorded(context, seriesId)
                    .SingleOrDefaultAsync(item => item.Recording.Number == episode, cancellationToken);
                return new RecordingLookup(found is null
                    ? null
                    : new FoundRecording(
                        ToSummary(found.Result, played.Seed, found.Recording.Saved),
                        played.VisionRadius,
                        new SavedBody(found.Recording.FormatVersion, found.Recording.Body)));
            },
            cancellationToken);

    private static Task<SavedSeries?> FindSeriesAsync(
        SimulationDbContext context, long id, CancellationToken cancellationToken) =>
        Project(context, context.Series.Where(series => series.Id == id)).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Internal for the database of the unit tests, which has no filter of its own.</summary>
    internal static IQueryable<Series> Filter(IQueryable<Series> all, SeriesFilter filter)
    {
        var matching = filter.States is { } states ? all.Where(series => states.Contains(series.State)) : all;
        return filter.Origin switch
        {
            null => matching,
            SeriesOrigin.LiveRun => matching.Where(
                series => series.RequestKey != null && series.RequestKey.StartsWith(LiveRunRequestKey.Prefix)),
            SeriesOrigin.Series => matching.Where(
                series => series.RequestKey == null || !series.RequestKey.StartsWith(LiveRunRequestKey.Prefix)),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter.Origin, "There is no such origin."),
        };
    }

    private static IQueryable<SavedSeries> Project(SimulationDbContext context, IQueryable<Series> selected) =>
        selected.Select(series => new SavedSeries
        {
            Id = series.Id,
            State = series.State,
            Settings = series.Settings,
            ReadyMap = series.ReadyMap,
            Recording = series.Recording,
            Recordings = context.Recordings.Count(recording => recording.SeriesId == series.Id),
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
        });

    private static IQueryable<RecordedResult> GetRecorded(SimulationDbContext context, long seriesId) =>
        context.Recordings
            .Where(recording => recording.SeriesId == seriesId)
            .Join(
                context.EpisodeResults,
                recording => new { recording.SeriesId, recording.Number },
                result => new { result.SeriesId, result.Number },
                (recording, result) => new RecordedResult { Recording = recording, Result = result });

    private static RecordingSummary ToSummary(SeriesEpisodeResult result, long seriesSeed, DateTimeOffset saved) => new(
        result.Number,
        result.Outcome,
        result.Turns,
        result.Steps,
        result.BlockedSteps,
        result.ShortestPath,
        EpisodeSeed.Derive(seriesSeed, result.Number),
        saved);

    /// <summary>
    /// SQL, because EF Core has no translation for a median. Sums of whole numbers are <c>bigint</c>, and the ratios are
    /// divided as <c>double precision</c>.
    /// </summary>
    private static Task<List<OutcomeTotals>> GetTotalsAsync(
        SimulationDbContext context, long seriesId, CancellationToken cancellationToken) =>
        context.Database.SqlQuery<OutcomeTotals>(
            $"""
            SELECT outcome AS "Outcome",
                count(*)::int AS "Episodes",
                sum(steps) AS "Steps",
                percentile_cont(0.5) WITHIN GROUP (ORDER BY steps) AS "MedianSteps",
                min(steps) AS "MinSteps",
                max(steps) AS "MaxSteps",
                sum(turns) AS "Turns",
                percentile_cont(0.5) WITHIN GROUP (ORDER BY turns) AS "MedianTurns",
                min(turns) AS "MinTurns",
                max(turns) AS "MaxTurns",
                sum(blocked_steps) AS "BlockedSteps",
                count(shortest_path)::int AS "EpisodesWithShortestPath",
                coalesce(sum(steps::double precision / shortest_path), 0) AS "PathRatios"
            FROM simulation.episode_results
            WHERE series_id = {seriesId}
            GROUP BY outcome
            """).ToListAsync(cancellationToken);

    /// <summary>All statements see the database as it was at the first one.</summary>
    private Task<T> ReadSnapshotAsync<T>(
        Func<SimulationDbContext, Task<T>> read, CancellationToken cancellationToken) =>
        ReadAsync(async context =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, cancellationToken);
            return await read(context);
        });

    private Task<T> ReadAsync<T>(Func<SimulationDbContext, Task<T>> read) => DatabaseErrors.GuardAsync(async () =>
    {
        // Before EF Core sees it: its exception for a malformed one could contain a part of the value.
        DatabaseErrors.CheckConnectionString(configuration.GetConnectionString(SimulationDbContext.ConnectionStringName));
        await using var context = contexts.CreateDbContext();
        context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await read(context);
    });

    private sealed class RecordedResult
    {
        public required SavedRecording Recording { get; init; }

        public required SeriesEpisodeResult Result { get; init; }
    }
}
