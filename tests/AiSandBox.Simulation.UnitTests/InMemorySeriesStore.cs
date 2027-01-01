using System.Reflection;
using System.Text;
using AiSandBox.Simulation.Application;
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
using AiSandBox.Simulation.Infrastructure;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The database of the unit tests. Copies on read and on save, so nothing is shared with the program. A save is one
/// transaction and fails when a changed series or training was saved by somebody else since it was read. A test can hold back
/// an access: release it, let it fail, let it save and then report a loss, or never answer.
/// </summary>
internal sealed partial class InMemorySeriesStore(StateWatch watch)
    : ISeriesUnitOfWorkFactory, IGetSeriesReader, IListSeriesReader, IGetSeriesResultsReader, IListRecordingsReader,
        IGetRecordingReader, IListPresetsReader, IListSeriesIdsReader, IListRecordingIdsReader
{
    private static readonly PropertyInfo[] StoredProperties =
        [.. typeof(Series).GetProperties().Where(property => property.CanWrite)];

    private readonly Lock gate = new();
    private readonly Dictionary<long, Row> rows = [];
    private readonly Dictionary<(long SeriesId, int Number), SeriesEpisodeResult> results = [];
    private readonly Dictionary<long, SavedReadyMap> readyMaps = [];
    private readonly Dictionary<(long SeriesId, int Number), SavedRecording> recordings = [];

    /// <summary>With the one of the migration. They never change, so they are not copied.</summary>
    private readonly List<SavedPreset> presets = [WithId(new SavedPreset("Default", new PresetSettings()), 1)];

    /// <summary>The lock of the table. Held until its unit is disposed.</summary>
    private bool presetsLocked;
    private readonly List<SeriesSave> saves = [];
    private readonly List<(Func<SeriesSave, bool> Matches, HeldAccess Access)> heldSaves = [];
    private readonly List<(SeriesState State, bool AfterReading, HeldAccess Access)> heldReads = [];
    private readonly Queue<HeldAccess> heldRecordingReads = [];
    private int recordingReads;
    private long lastPresetId = 1;
    private long lastId;
    private long lastVersion;
    private int openUnits;
    private bool available = true;
    private Func<SeriesSave, bool> rejectsSave = _ => false;

    /// <summary>False: every access fails at once.</summary>
    public bool Available
    {
        get => Volatile.Read(ref available);
        set => Volatile.Write(ref available, value);
    }

    /// <summary>Every save for which it returns true fails and saves nothing. Reads go on to work.</summary>
    public Func<SeriesSave, bool> RejectsSave
    {
        get => Volatile.Read(ref rejectsSave);
        set => Volatile.Write(ref rejectsSave, value);
    }

    /// <summary>How often a recording was read as a whole by a query.</summary>
    public int RecordingReads => Volatile.Read(ref recordingReads);

    /// <summary>Units of work that are not disposed yet.</summary>
    public int OpenUnits => Volatile.Read(ref openUnits);

    public IReadOnlyList<SeriesSave> Saves
    {
        get
        {
            lock (gate)
            {
                return [.. saves];
            }
        }
    }

    public ISeriesUnitOfWork Create()
    {
        Interlocked.Increment(ref openUnits);
        return new UnitOfWork(this);
    }

    /// <summary>A copy of the saved series, null when there is none.</summary>
    public Series? Find(long id)
    {
        lock (gate)
        {
            return rows.TryGetValue(id, out var row) ? Copy(row.Series) : null;
        }
    }

    public IReadOnlyList<SeriesEpisodeResult> GetResults(long seriesId)
    {
        lock (gate)
        {
            return [.. results.Values.Where(result => result.SeriesId == seriesId).OrderBy(result => result.Number)];
        }
    }

    /// <summary>Null when the series has none.</summary>
    public SavedReadyMap? GetReadyMap(long seriesId)
    {
        lock (gate)
        {
            return readyMaps.GetValueOrDefault(seriesId);
        }
    }

    public IReadOnlyList<SavedRecording> GetRecordings(long seriesId)
    {
        lock (gate)
        {
            return
            [
                .. recordings.Values.Where(recording => recording.SeriesId == seriesId)
                    .OrderBy(recording => recording.Number),
            ];
        }
    }

    /// <summary>Damages the saved ready map of a series.</summary>
    /// <param name="json">Null: the row is missing.</param>
    public void ReplaceReadyMap(long seriesId, int version, string? json)
    {
        lock (gate)
        {
            readyMaps.Remove(seriesId);
            if (json is not null)
            {
                readyMaps.Add(seriesId, WithoutSeries(rows[seriesId].Series, version, Encoding.UTF8.GetBytes(json)));
            }
        }
    }

    /// <summary>Damages a saved recording.</summary>
    public void ReplaceRecording(long seriesId, int number, int version, string json)
    {
        lock (gate)
        {
            recordings[(seriesId, number)] = new SavedRecording(
                seriesId, number, version, recordings[(seriesId, number)].Saved, Encoding.UTF8.GetBytes(json));
        }
    }

    public Task UntilStateAsync(long id, SeriesState state) => watch.UntilAsync(
        () => Find(id)?.State == state, $"series {id} is {state}");

    /// <summary>Holds back the next save that matches.</summary>
    public HeldAccess HoldSave(Func<SeriesSave, bool> matches)
    {
        var access = new HeldAccess();
        lock (gate)
        {
            heldSaves.Add((matches, access));
        }

        return access;
    }

    /// <summary>Holds back the next query for series in this state.</summary>
    /// <param name="state">One of the states of the query.</param>
    /// <param name="afterReading">The query has already read, so it returns what was saved before it was held.</param>
    public HeldAccess HoldRead(SeriesState state, bool afterReading = false)
    {
        var access = new HeldAccess();
        lock (gate)
        {
            heldReads.Add((state, afterReading, access));
        }

        return access;
    }

    /// <summary>Holds back the next query for a recording. It has already read, so it returns what was saved before.</summary>
    public HeldAccess HoldRecordingRead()
    {
        var access = new HeldAccess();
        lock (gate)
        {
            heldRecordingReads.Enqueue(access);
        }

        return access;
    }

    public Task<SavedSeries?> FindAsync(long id, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(rows.TryGetValue(id, out var row) ? ToSavedSeries(row.Series) : null);
        }
    }

    public Task<SavedSeriesPage> ListAsync(
        SeriesFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            Series[] matching = [.. SeriesReader.Filter(rows.Values.Select(row => row.Series).AsQueryable(), filter)];
            return Task.FromResult(new SavedSeriesPage(
                [.. matching.OrderByDescending(series => series.Id).Skip(skip).Take(take).Select(ToSavedSeries)],
                matching.Length));
        }
    }

    public Task<IReadOnlyList<ListedSeries>> ListSeriesIdsAsync(SeriesFilter filter, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<ListedSeries>>(
            [
                .. SeriesReader.Filter(rows.Values.Select(row => row.Series).AsQueryable(), filter)
                    .OrderByDescending(series => series.Id)
                    .Select(series => new ListedSeries(series.Id, series.State)),
            ]);
        }
    }

    public Task<IReadOnlyList<int>?> ListRecordingIdsAsync(long seriesId, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<int>?>(rows.ContainsKey(seriesId)
                ? [.. GetRecordings(seriesId).Select(recording => recording.Number)]
                : null);
        }
    }

    public Task<IReadOnlyList<Preset>> ListPresetsAsync(CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<Preset>>(
            [
                .. presets.OrderBy(preset => preset.NormalizedName, StringComparer.Ordinal)
                    .Select(preset => new Preset(
                        preset.Id,
                        preset.Name,
                        preset.Settings,
                        GetModelName(preset.Settings.ModelId),
                        GetModelName(preset.Settings.Enemies.ModelId))),
            ]);
        }
    }

    /// <summary>Without the totals: they are calculated by the real database and tested there.</summary>
    public Task<SavedSeriesResults?> FindResultsAsync(long seriesId, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            var map = readyMaps.GetValueOrDefault(seriesId);
            return Task.FromResult(rows.TryGetValue(seriesId, out var row)
                ? new SavedSeriesResults(
                    ToSavedSeries(row.Series), map is null ? null : new SavedBody(map.FormatVersion, map.Body), [])
                : null);
        }
    }

    public Task<RecordingList?> ListRecordingsAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            if (!rows.TryGetValue(seriesId, out var row))
            {
                return Task.FromResult<RecordingList?>(null);
            }

            if (row.Series.Recording is not { } settings)
            {
                return Task.FromResult<RecordingList?>(new RecordingList([], 0, null, null));
            }

            var recorded = GetRecordings(seriesId);
            return Task.FromResult<RecordingList?>(new RecordingList(
                [.. recorded.Skip(skip).Take(take).Select(ToSummary)],
                recorded.Count,
                settings.Maximum,
                GetResults(seriesId).Count(RecordingFilter.ToExpression(settings).Compile())));
        }
    }

    public async Task<RecordingLookup?> FindRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken)
    {
        CheckAvailable();
        Interlocked.Increment(ref recordingReads);
        RecordingLookup? found;
        HeldAccess? held;
        lock (gate)
        {
            found = !rows.ContainsKey(seriesId)
                ? null
                : new RecordingLookup(recordings.TryGetValue((seriesId, episode), out var recording)
                    ? new FoundRecording(
                        ToSummary(recording),
                        rows[seriesId].Series.Settings.VisionRadius,
                        rows[seriesId].Series.Settings.Enemies.VisionRadius,
                        rows[seriesId].Series.Settings.ActorBrain,
                        rows[seriesId].Series.Settings.Enemies.Brain,
                        new SavedBody(recording.FormatVersion, recording.Body))
                    : null);
            heldRecordingReads.TryDequeue(out held);
        }

        if (held is not null)
        {
            await held.WaitAsync();
        }

        return found;
    }

    private static SavedPreset WithId(SavedPreset preset, long id)
    {
        typeof(SavedPreset).GetProperty(nameof(SavedPreset.Id))!.SetValue(preset, id);
        return preset;
    }

    /// <summary>Called under the lock.</summary>
    private RecordingSummary ToSummary(SavedRecording recording)
    {
        var result = results[(recording.SeriesId, recording.Number)];
        return new RecordingSummary(
            recording.Number,
            result.Outcome,
            result.CaughtBy,
            result.Turns,
            result.Steps,
            result.AllSteps,
            result.BlockedSteps,
            result.ShortestPath,
            EpisodeSeed.Derive(rows[recording.SeriesId].Series.Seed, recording.Number),
            recording.Saved);
    }

    /// <summary>Like a map that was read.</summary>
    private static SavedReadyMap WithoutSeries(Series series, int version, byte[] body)
    {
        var map = new SavedReadyMap(series, version, body);
        typeof(SavedReadyMap).GetProperty(nameof(SavedReadyMap.Series))!.SetValue(map, null);
        return map;
    }

    /// <summary>Called under the lock.</summary>
    private SavedSeries ToSavedSeries(Series series) => new()
    {
        Id = series.Id,
        State = series.State,
        Settings = series.Settings,
        ModelName = GetModelName(series.Settings.ModelId),
        DeletedModelName = series.DeletedModelName,
        EnemyModelName = GetModelName(series.Settings.Enemies.ModelId),
        DeletedEnemyModelName = series.DeletedEnemyModelName,
        ReadyMap = series.ReadyMap,
        Recording = series.Recording,
        Recordings = recordings.Keys.Count(key => key.SeriesId == series.Id),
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
        Queue = GetQueue().Find(QueueItemKind.Series, series.Id),
    };

    private static Series Copy(Series series) =>
        (Series)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(series, null)!;

    private static bool AreEqual(Series first, Series second) =>
        StoredProperties.All(property => Equals(property.GetValue(first), property.GetValue(second)));

    private void Pulse() => watch.Pulse();

    private Task UntilPresetsLockedAsync() => watch.UntilAsync(
        () =>
        {
            lock (gate)
            {
                var free = !presetsLocked;
                presetsLocked = true;
                return free;
            }
        },
        "the lock of the presets");

    private void CheckAvailable()
    {
        if (!Available)
        {
            throw new DatabaseLostException("planned");
        }
    }

    private HeldAccess? TakeHeldRead(IReadOnlyCollection<SeriesState> states, bool afterReading)
    {
        lock (gate)
        {
            var index = heldReads.FindIndex(
                item => item.AfterReading == afterReading && states.Contains(item.State));
            if (index < 0)
            {
                return null;
            }

            var access = heldReads[index].Access;
            heldReads.RemoveAt(index);
            return access;
        }
    }

    private HeldAccess? TakeHeldSave(SeriesSave save)
    {
        lock (gate)
        {
            var index = heldSaves.FindIndex(item => item.Matches(save));
            if (index < 0)
            {
                return null;
            }

            var access = heldSaves[index].Access;
            heldSaves.RemoveAt(index);
            return access;
        }
    }

    private sealed record Row(Series Series, long Version);

    private sealed partial class UnitOfWork(InMemorySeriesStore store) : ISeriesUnitOfWork
    {
        private readonly Dictionary<long, (Series Series, Row Read)> loaded = [];
        private readonly List<Series> added = [];
        private readonly List<Series> removed = [];
        private readonly List<SeriesEpisodeResult> addedResults = [];
        private readonly List<SavedReadyMap> addedMaps = [];
        private readonly List<SavedRecording> addedRecordings = [];
        private readonly List<(long SeriesId, int Number)> removedRecordings = [];
        private readonly List<SavedPreset> addedPresets = [];
        private readonly List<SavedPreset> removedPresets = [];
        private bool locksPresets;
        private bool saved;

        public Task<Series?> FindAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult(Load(rows => rows.Where(row => row.Series.Id == id)).SingleOrDefault());

        public Task<Series?> FindByRequestKeyAsync(string requestKey, CancellationToken cancellationToken) =>
            Task.FromResult(Load(rows => rows.Where(row => row.Series.RequestKey == requestKey)).SingleOrDefault());

        public Task<IReadOnlyList<Series>> GetByStatesAsync(
            IReadOnlyCollection<SeriesState> states, CancellationToken cancellationToken) =>
            ReadAsync<IReadOnlyList<Series>>(states, () => LoadByStates(states));

        private List<Series> LoadByStates(IReadOnlyCollection<SeriesState> states) =>
            Load(rows => rows.Where(row => states.Contains(row.Series.State)));

        /// <summary>One read, which a test can hold back before or after.</summary>
        private async Task<T> ReadAsync<T>(IReadOnlyCollection<SeriesState> states, Func<T> read)
        {
            if (store.TakeHeldRead(states, afterReading: false) is { } held)
            {
                await held.WaitAsync();
            }

            var found = read();
            if (store.TakeHeldRead(states, afterReading: true) is { } heldAfterwards)
            {
                await heldAfterwards.WaitAsync();
            }

            return found;
        }

        public Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                return Task.FromResult(
                    store.rows.Values.Select(row => row.Series.QueuePosition)
                        .Concat(store.trainings.Values.Select(training => training.QueuePosition))
                        .DefaultIfEmpty()
                        .Max() + 1);
            }
        }

        public Task<IReadOnlyList<int>> GetSavedEpisodeNumbersAsync(long seriesId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult<IReadOnlyList<int>>([.. store.GetResults(seriesId).Select(result => result.Number)]);
        }

        public Task<SavedReadyMap?> FindReadyMapAsync(long seriesId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.GetReadyMap(seriesId));
        }

        public Task<SavedRecording?> FindRecordingAsync(long seriesId, int number, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.GetRecordings(seriesId).SingleOrDefault(recording => recording.Number == number));
        }

        public Task<int> CountRecordingsAsync(long seriesId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.GetRecordings(seriesId).Count);
        }

        public void AddReadyMap(SavedReadyMap readyMap) => addedMaps.Add(readyMap);

        public void AddRecordings(IReadOnlyCollection<SavedRecording> recordings) => addedRecordings.AddRange(recordings);

        public Task<int> RemoveRecordingsAsync(long seriesId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            var found = store.GetRecordings(seriesId);
            removedRecordings.AddRange(found.Select(recording => (recording.SeriesId, recording.Number)));
            return Task.FromResult(found.Count);
        }

        public Task<bool> RemoveRecordingAsync(long seriesId, int number, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            var exists = store.GetRecordings(seriesId).Any(recording => recording.Number == number);
            if (exists)
            {
                removedRecordings.Add((seriesId, number));
            }

            return Task.FromResult(exists);
        }

        public async Task<PresetList> LockPresetsAsync(CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            await store.UntilPresetsLockedAsync();
            locksPresets = true;
            lock (store.gate)
            {
                return new PresetList(store.presets);
            }
        }

        public void Add(SavedPreset preset) => addedPresets.Add(preset);

        public void Remove(SavedPreset preset) => removedPresets.Add(preset);

        public void Add(Series series) => added.Add(series);

        public void Remove(Series series) => removed.Add(series);

        public void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results) => addedResults.AddRange(results);

        public async Task SaveAsync(CancellationToken cancellationToken)
        {
            Assert.IsFalse(saved, "A unit of work is saved once.");
            saved = true;
            store.CheckAvailable();
            var changed = loaded.Values
                .Where(item => !removed.Contains(item.Series) && !AreEqual(item.Series, item.Read.Series))
                .Select(item => item.Series)
                .ToList();
            var save = new SeriesSave(
                [.. added, .. changed],
                [.. removed.Select(series => series.Id)],
                addedResults.Count,
                addedRecordings.Count,
                removedRecordings.Count,
                addedPresets.Count + removedPresets.Count)
            {
                Trainings = [.. addedTrainings, .. GetChangedTrainings()],
                RemovedTrainings = [.. removedTrainings.Select(training => training.Id)],
                Models = [.. addedModels.Select(item => item.Model)],
                Points = [.. addedPoints],
            };
            if (save.Series.Count + save.Removed.Count + save.Results + save.Recordings + save.RemovedRecordings
                + save.Presets + save.Trainings.Count + save.RemovedTrainings.Count == 0)
            {
                return;
            }

            if (store.RejectsSave(save))
            {
                throw new DatabaseLostException("planned");
            }

            var failure = store.TakeHeldSave(save) is { } held ? await held.WaitAsync() : null;
            Commit(changed, save);
            store.Pulse();
            if (failure is not null)
            {
                throw failure;
            }
        }

        public ValueTask DisposeAsync()
        {
            if (locksPresets)
            {
                lock (store.gate)
                {
                    store.presetsLocked = false;
                }
            }

            Interlocked.Decrement(ref store.openUnits);
            store.Pulse();
            return ValueTask.CompletedTask;
        }

        private List<Series> Load(Func<IEnumerable<Row>, IEnumerable<Row>> query)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                var found = new List<Series>();
                foreach (var row in query(
                    store.rows.Values.OrderBy(row => row.Series.QueuePosition).ThenBy(row => row.Series.Id)))
                {
                    var id = row.Series.Id;
                    if (!loaded.TryGetValue(id, out var item))
                    {
                        item = (Copy(row.Series), row);
                        loaded.Add(id, item);
                    }

                    found.Add(item.Series);
                }

                return found;
            }
        }

        private void Commit(List<Series> changed, SeriesSave save)
        {
            lock (store.gate)
            {
                foreach (var series in changed.Concat(removed))
                {
                    if (!store.rows.TryGetValue(series.Id, out var row)
                        || row.Version != loaded[series.Id].Read.Version)
                    {
                        throw new DatabaseLostException("saved by somebody else");
                    }
                }

                if (addedResults.Any(result => store.results.ContainsKey((result.SeriesId, result.Number))))
                {
                    throw new InvalidOperationException("An episode was saved twice.");
                }

                if (removedRecordings.Any(key => !store.recordings.ContainsKey(key)))
                {
                    throw new DatabaseLostException("saved by somebody else");
                }

                // The unique indexes.
                if (added.Any(series => series.RequestKey is { } key
                    && store.rows.Values.Any(row => row.Series.RequestKey == key)))
                {
                    throw new RequestKeyTakenException();
                }

                CheckExperiments(save);
                CheckTrainings(save);
                if (addedPresets.Any(preset => store.presets.Any(other => other.NormalizedName == preset.NormalizedName)))
                {
                    throw new PresetNameTakenException();
                }

                // The keys of the tables.
                if (addedMaps.Any(map => !added.Contains(map.Series!))
                    || addedRecordings.Any(recording => store.recordings.ContainsKey((recording.SeriesId, recording.Number))
                        || !addedResults.Any(
                            result => (result.SeriesId, result.Number) == (recording.SeriesId, recording.Number))))
                {
                    throw new InvalidOperationException("A ready map without its new series, or a recording without its new result.");
                }

                foreach (var result in addedResults)
                {
                    store.results.Add((result.SeriesId, result.Number), result);
                }

                foreach (var series in added)
                {
                    typeof(Series).GetProperty(nameof(Series.Id))!.SetValue(series, ++store.lastId);
                }

                foreach (var map in addedMaps)
                {
                    var copy = WithoutSeries(map.Series!, map.FormatVersion, map.Body);
                    store.readyMaps.Add(copy.SeriesId, copy);
                }

                foreach (var recording in addedRecordings)
                {
                    store.recordings.Add((recording.SeriesId, recording.Number), recording);
                }

                store.presets.RemoveAll(removedPresets.Contains);
                store.presets.AddRange(addedPresets.Select(preset => WithId(preset, ++store.lastPresetId)));

                foreach (var key in removedRecordings)
                {
                    store.recordings.Remove(key);
                }

                foreach (var series in added.Concat(changed))
                {
                    store.rows[series.Id] = new Row(Copy(series), ++store.lastVersion);
                }

                foreach (var series in removed)
                {
                    store.rows.Remove(series.Id);
                    store.readyMaps.Remove(series.Id);
                    foreach (var key in store.results.Keys.Where(key => key.SeriesId == series.Id).ToList())
                    {
                        store.results.Remove(key);
                        store.recordings.Remove(key);
                    }
                }

                CommitExperiments();
                CommitTrainings(save);
                store.saves.Add(save with
                {
                    Series = [.. save.Series.Select(Copy)],
                    Trainings = [.. save.Trainings.Select(CopyTraining)],
                });
            }
        }
    }
}

/// <summary>What one transaction saves.</summary>
/// <param name="Series">New and changed ones.</param>
/// <param name="Removed">The ids of deleted ones.</param>
/// <param name="Results">The number of new results.</param>
/// <param name="Recordings">The number of new recordings.</param>
/// <param name="RemovedRecordings">The number of recordings deleted without their series.</param>
/// <param name="Presets">The number of new and deleted presets.</param>
internal sealed record SeriesSave(
    IReadOnlyList<Series> Series,
    IReadOnlyList<long> Removed,
    int Results,
    int Recordings,
    int RemovedRecordings,
    int Presets)
{
    /// <summary>New and changed ones.</summary>
    public IReadOnlyList<Training> Trainings { get; init; } = [];

    /// <summary>The ids of deleted ones.</summary>
    public IReadOnlyList<long> RemovedTrainings { get; init; } = [];

    /// <summary>Of a finished stage, one for each side that has learned.</summary>
    public IReadOnlyList<SavedModel> Models { get; init; } = [];

    /// <summary>New ones.</summary>
    public IReadOnlyList<TrainingPoint> Points { get; init; } = [];

    /// <summary>The only one. Null when there is none.</summary>
    public SavedModel? Model => Models.SingleOrDefault();

    /// <summary>Saves this state of any training.</summary>
    public bool Has(TrainingState state) => Trainings.Any(training => training.State == state);

    /// <summary>Saves this state of any series.</summary>
    public bool Has(SeriesState state) => Series.Any(series => series.State == state);
}

/// <summary>An access that waits for the test. Without an answer it never ends, also when it is cancelled.</summary>
internal sealed class HeldAccess
{
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Exception?> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends when the program has got to the access.</summary>
    public Task Reached => reached.Task.WaitAsync(StateWatch.HangLimit);

    public void Release() => answer.SetResult(null);

    /// <summary>Nothing is saved.</summary>
    public void Fail(Exception exception) => answer.SetException(exception);

    /// <summary>Everything is saved, but the program gets the exception.</summary>
    public void SaveThenFail(Exception exception) => answer.SetResult(exception);

    /// <summary>Returns the exception to throw after the save.</summary>
    public Task<Exception?> WaitAsync()
    {
        reached.TrySetResult();
        return answer.Task;
    }
}
