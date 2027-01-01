using System.Data;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>
/// Owns its context: one context is one unit of work, one <c>SaveChanges</c> is one transaction. A lock, and two reads of one
/// moment, need a transaction that begins earlier.
/// </summary>
internal sealed class SeriesUnitOfWork(SimulationDbContext context) : ISeriesUnitOfWork
{
    /// <summary>
    /// Conflicts with itself and with every change of a row, not with reading. Not SHARE: two transactions could both have
    /// it and then wait for each other.
    /// </summary>
    private const string LockPresets =
        $"LOCK TABLE {SimulationDbContext.Schema}.{SavedPresetMapping.Table} IN SHARE ROW EXCLUSIVE MODE";

    /// <summary>The sequence of the identity column.</summary>
    private const string NextTrainingId =
        $"""
        SELECT nextval(pg_get_serial_sequence('{SimulationDbContext.Schema}.{TrainingMapping.Table}', '{TrainingMapping.IdColumn}'))
        """;

    private const string NextExperimentId =
        $"""
        SELECT nextval(pg_get_serial_sequence('{SimulationDbContext.Schema}.{ExperimentMapping.Table}', '{ExperimentMapping.IdColumn}'))
        """;

    private const string LockExperiment =
        $"SELECT 1 FROM {SimulationDbContext.Schema}.{ExperimentMapping.Table} WHERE {ExperimentMapping.IdColumn} = {{0}} "
        + "FOR UPDATE";

    private const string SelectTraining =
        $"SELECT 1 FROM {SimulationDbContext.Schema}.{TrainingMapping.Table} WHERE {TrainingMapping.IdColumn} = {{0}}";

    /// <summary>Conflicts with a deletion of the row, not with a save of a running training.</summary>
    private const string LockModel = $"{SelectTraining} FOR KEY SHARE";

    private const string LockTrainingToDelete = $"{SelectTraining} FOR UPDATE";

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

    public Task<QueueContent> GetOpenAsync(CancellationToken cancellationToken) => GetQueueAsync(
        [SeriesState.Running, SeriesState.Interrupted, SeriesState.Queued],
        [TrainingState.Running, TrainingState.Queued],
        cancellationToken);

    public Task<QueueContent> GetRunningAsync(CancellationToken cancellationToken) =>
        GetQueueAsync([SeriesState.Running], [TrainingState.Running], cancellationToken);

    public Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            var lastSeries = await context.Series.MaxAsync(series => (long?)series.QueuePosition, cancellationToken) ?? 0;
            var lastTraining =
                await context.Trainings.MaxAsync(training => (long?)training.QueuePosition, cancellationToken) ?? 0;
            return Math.Max(lastSeries, lastTraining) + 1;
        });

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
            context.Recordings.RemoveRange(numbers.Select(number => ToDelete(seriesId, number)));
            return numbers.Count;
        });

    public Task<bool> RemoveRecordingAsync(long seriesId, int number, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            var exists = await context.Recordings.AnyAsync(
                recording => recording.SeriesId == seriesId && recording.Number == number, cancellationToken);
            if (exists)
            {
                context.Recordings.Remove(ToDelete(seriesId, number));
            }

            return exists;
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

    public Task<Training?> FindTrainingAsync(long id, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => TrainingsWithStages.SingleOrDefaultAsync(training => training.Id == id, cancellationToken));

    public Task<Training?> FindModelToUseAsync(long trainingId, CancellationToken cancellationToken) =>
        FindLockedTrainingAsync(LockModel, trainingId, cancellationToken);

    public Task<Training?> FindTrainingToDeleteAsync(long id, CancellationToken cancellationToken) =>
        FindLockedTrainingAsync(LockTrainingToDelete, id, cancellationToken);

    public Task<SavedModel?> FindModelAsync(long trainingId, ActorSide side, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.Models.AsNoTracking().SingleOrDefaultAsync(
            model => model.TrainingId == trainingId && model.Side == side, cancellationToken));

    public Task<Training?> FindTrainingByRequestKeyAsync(string requestKey, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => TrainingsWithStages.SingleOrDefaultAsync(
            training => training.RequestKey == requestKey, cancellationToken));

    public Task<bool> IsNameTakenAsync(Training training, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.Trainings.AnyAsync(
            other => other.NormalizedName == training.NormalizedName && other.Id != training.Id, cancellationToken));

    public Task<long> GetNextTrainingIdAsync(CancellationToken cancellationToken) =>
        GetNextIdAsync(NextTrainingId, cancellationToken);

    public Task<StartedExperiment?> FindStartedExperimentAsync(string requestKey, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            () => ExperimentReader.SelectStarted(context, requestKey).FirstOrDefaultAsync(cancellationToken));

    public Task<bool> IsNameTakenAsync(Experiment experiment, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.Experiments.AnyAsync(
            other => other.NormalizedName == experiment.NormalizedName && other.Id != experiment.Id, cancellationToken));

    public Task<string?> FindNameOfTrainingAsync(IReadOnlyList<string> names, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            string[] normalized = [.. names.Select(UserGivenName.Normalize)];
            var taken = await context.Trainings
                .Where(training => normalized.Contains(training.NormalizedName))
                .Select(training => training.NormalizedName)
                .ToListAsync(cancellationToken);
            return names.FirstOrDefault(name => taken.Contains(UserGivenName.Normalize(name)));
        });

    public Task<long> GetNextExperimentIdAsync(CancellationToken cancellationToken) =>
        GetNextIdAsync(NextExperimentId, cancellationToken);

    public Task<long?> FindExperimentIdAsync(long trainingId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(() => context.Trainings
            .Where(training => training.Id == trainingId)
            .Select(training => training.ExperimentId)
            .SingleOrDefaultAsync(cancellationToken));

    public Task<Experiment?> LockExperimentAsync(long id, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            transaction ??= await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlRawAsync(LockExperiment, [id], cancellationToken);
            return await context.Experiments.SingleOrDefaultAsync(experiment => experiment.Id == id, cancellationToken);
        });

    public Task<IReadOnlyList<VariantState>> GetVariantsAsync(long experimentId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync<IReadOnlyList<VariantState>>(
            async () => await context.Trainings
                .Where(training => training.ExperimentId == experimentId)
                .OrderBy(training => training.Id)
                .Select(training => new VariantState(training.Id, training.State))
                .ToListAsync(cancellationToken));

    public void Add(Experiment experiment) => context.Experiments.Add(experiment);

    public void Remove(Experiment experiment) => context.Experiments.Remove(experiment);

    public Task<IReadOnlyList<Series>> GetByModelAsync(long modelId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync<IReadOnlyList<Series>>(
            async () => await context.Series
                .Where(series => series.Settings.ModelId == modelId || series.Settings.Enemies.ModelId == modelId)
                .OrderBy(series => series.Id)
                .ToListAsync(cancellationToken));

    public Task<IReadOnlyList<Training>> GetTrainingsByModelAsync(long modelId, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync<IReadOnlyList<Training>>(
            async () => await TrainingsWithStages
                .Where(training => training.Settings.ModelId == modelId || training.Settings.Enemies.ModelId == modelId)
                .OrderBy(training => training.Id)
                .ToListAsync(cancellationToken));

    public void Add(Training training) => context.Trainings.Add(training);

    /// <summary>The database deletes the models and the points, which are not loaded for it.</summary>
    public void Remove(Training training) => context.Trainings.Remove(training);

    public void SetModel(SavedModel model, bool isFirst)
    {
        // When the earlier one is gone, the save fails.
        if (isFirst)
        {
            context.Models.Add(model);
        }
        else
        {
            context.Models.Update(model);
        }
    }

    public void AddPoints(IReadOnlyCollection<TrainingPoint> points) => context.TrainingPoints.AddRange(points);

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

    /// <summary>
    /// The statements after the lock see what was committed while it was waited for: the transaction is READ COMMITTED.
    /// </summary>
    private Task<Training?> FindLockedTrainingAsync(string lockStatement, long id, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            transaction ??= await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlRawAsync(lockStatement, [id], cancellationToken);
            return await FindTrainingAsync(id, cancellationToken);
        });

    private Task<long> GetNextIdAsync(string statement, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(
            async () => (await context.Database.SqlQueryRaw<long>(statement).ToListAsync(cancellationToken))[0]);

    /// <summary>
    /// A deletion needs only the key, so the other values are not read. Not ExecuteDelete: it would delete at once, outside of
    /// the transaction of <see cref="SaveAsync"/>.
    /// </summary>
    private static SavedRecording ToDelete(long seriesId, int number) => new(seriesId, number, 0, default, []);

    private IQueryable<Training> TrainingsWithStages =>
        context.Trainings.Include(training => training.Stages.OrderBy(stage => stage.Number));

    /// <summary>
    /// In a snapshot: with one per statement, a start that was given up could be committed between the two reads and overtake
    /// what was started before it.
    /// </summary>
    private Task<QueueContent> GetQueueAsync(
        SeriesState[] seriesStates, TrainingState[] trainingStates, CancellationToken cancellationToken) =>
        DatabaseErrors.GuardAsync(async () =>
        {
            transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            return new QueueContent(
                await GetByStatesAsync(seriesStates, cancellationToken),
                await TrainingsWithStages
                    .Where(training => trainingStates.Contains(training.State))
                    .OrderBy(training => training.QueuePosition)
                    .ThenBy(training => training.Id)
                    .ToListAsync(cancellationToken));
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
