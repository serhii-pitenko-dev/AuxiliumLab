using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetRecording;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.GetSeriesResults;
using AiSandBox.Simulation.Application.Queries.ListPresets;
using AiSandBox.Simulation.Application.Queries.ListRecordingIds;
using AiSandBox.Simulation.Application.Queries.ListRecordings;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Application.Queries.ListSeriesIds;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesReader(DatabaseReader database)
    : IGetSeriesReader, IListSeriesReader, IGetSeriesResultsReader, IListRecordingsReader, IGetRecordingReader,
        IListPresetsReader, IListSeriesIdsReader, IListRecordingIdsReader
{
    public Task<SavedSeries?> FindAsync(long id, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(context => FindSeriesAsync(context, id, cancellationToken), cancellationToken);

    public Task<SavedSeriesPage> ListAsync(
        SeriesFilter filter, int skip, int take, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context =>
            {
                var matching = Filter(context.Series, filter);
                var page = await Project(
                        context, matching.OrderByDescending(series => series.Id).Skip(skip).Take(take))
                    .ToListAsync(cancellationToken);
                return new SavedSeriesPage(
                    await AddPlacesAsync(context, page, cancellationToken), await matching.CountAsync(cancellationToken));
            },
            cancellationToken);

    public Task<IReadOnlyList<ListedSeries>> ListSeriesIdsAsync(
        SeriesFilter filter, CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<ListedSeries>>(async context => await Filter(context.Series, filter)
            .OrderByDescending(series => series.Id)
            .Select(series => new ListedSeries(series.Id, series.State))
            .ToListAsync(cancellationToken));

    public Task<IReadOnlyList<int>?> ListRecordingIdsAsync(long seriesId, CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<int>?>(async context => await context.Series
            .Where(series => series.Id == seriesId)
            .Select(series => context.Recordings
                .Where(recording => recording.SeriesId == series.Id)
                .OrderBy(recording => recording.Number)
                .Select(recording => recording.Number)
                .ToList())
            .SingleOrDefaultAsync(cancellationToken));

    public Task<IReadOnlyList<Preset>> ListPresetsAsync(CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<Preset>>(async context => await context.Presets
            .OrderBy(preset => preset.NormalizedName)
            .Select(preset => new Preset(
                preset.Id,
                preset.Name,
                preset.Settings,
                context.Trainings
                    .Where(training => training.Id == preset.Settings.ModelId)
                    .Select(training => training.Name)
                    .FirstOrDefault(),
                context.Trainings
                    .Where(training => training.Id == preset.Settings.Enemies.ModelId)
                    .Select(training => training.Name)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken));

    public Task<SavedSeriesResults?> FindResultsAsync(long seriesId, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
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
        database.ReadSnapshotAsync(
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
        database.ReadSnapshotAsync(
            async context =>
            {
                var played = await context.Series
                    .Where(series => series.Id == seriesId)
                    .Select(series => new
                    {
                        series.Seed,
                        series.Settings.VisionRadius,
                        EnemyVisionRadius = series.Settings.Enemies.VisionRadius,
                        series.Settings.ActorBrain,
                        EnemyBrain = series.Settings.Enemies.Brain,
                    })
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
                        played.EnemyVisionRadius,
                        played.ActorBrain,
                        played.EnemyBrain,
                        new SavedBody(found.Recording.FormatVersion, found.Recording.Body)));
            },
            cancellationToken);

    /// <summary>Called in a snapshot.</summary>
    private static async Task<SavedSeries?> FindSeriesAsync(
        SimulationDbContext context, long id, CancellationToken cancellationToken)
    {
        var found = await Project(context, context.Series.Where(series => series.Id == id))
            .SingleOrDefaultAsync(cancellationToken);
        return found is null ? null : (await AddPlacesAsync(context, [found], cancellationToken))[0];
    }

    private static async Task<IReadOnlyList<SavedSeries>> AddPlacesAsync(
        SimulationDbContext context, IReadOnlyList<SavedSeries> series, CancellationToken cancellationToken)
    {
        if (series.All(item => item.State != SeriesState.Queued))
        {
            return series;
        }

        var queue = await context.ReadQueueAsync(cancellationToken);
        return [.. series.Select(item => item with { Queue = queue.Find(QueueItemKind.Series, item.Id) })];
    }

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
            ModelName = context.Trainings
                .Where(training => training.Id == series.Settings.ModelId)
                .Select(training => training.Name)
                .FirstOrDefault(),
            DeletedModelName = series.DeletedModelName,
            EnemyModelName = context.Trainings
                .Where(training => training.Id == series.Settings.Enemies.ModelId)
                .Select(training => training.Name)
                .FirstOrDefault(),
            DeletedEnemyModelName = series.DeletedEnemyModelName,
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
        result.CaughtBy,
        result.Turns,
        result.Steps,
        result.AllSteps,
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
                count(walked_into_enemy)::int AS "EpisodesWithCollisions",
                count(*) FILTER (WHERE walked_into_enemy) AS "WalkedIntoEnemy",
                coalesce(sum(all_steps - steps) FILTER (WHERE walked_into_enemy IS NOT NULL), 0) AS "EnemySteps",
                coalesce(sum(enemy_steps_blocked_by_enemy), 0) AS "EnemyStepsBlockedByEnemy",
                count(shortest_path)::int AS "EpisodesWithShortestPath",
                coalesce(sum(steps::double precision / shortest_path), 0) AS "PathRatios"
            FROM simulation.episode_results
            WHERE series_id = {seriesId}
            GROUP BY outcome
            """).ToListAsync(cancellationToken);


    private sealed class RecordedResult
    {
        public required SavedRecording Recording { get; init; }

        public required SeriesEpisodeResult Result { get; init; }
    }
}
