using System.Collections;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// One run of a series that was saved as running: its episodes, the results that are not saved yet, and the saves up to
/// the last one.
/// </summary>
internal sealed class SeriesRun : IQueueRun, IDisposable
{
    /// <summary>
    /// The most results of one save, and the number of waiting results at which no new episode starts. The bytes of
    /// <see cref="RecordingBuffer"/> do the same.
    /// </summary>
    internal const int BatchSize = 1000;

    /// <summary>The longest time that an outcome waits for a save to start.</summary>
    internal static readonly TimeSpan OutcomeLimit = TimeSpan.FromSeconds(1);

    /// <summary>The longest time between two saves, also when no episode ends.</summary>
    internal static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(10);

    private readonly SeriesDatabase database;
    private readonly IEpisodeRunner episodeRunner;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<SeriesRun> logger;

    private readonly SeriesSettings settings;
    private readonly long seed;
    private readonly int threads;
    private readonly int failedEpisodesLimit;

    /// <summary>Gets its model at the start of the run, before any episode.</summary>
    private EpisodeSetup episodeSetup;

    /// <summary>The bytes of the waiting recordings that make a batch full.</summary>
    private readonly long bufferBytes;

    /// <summary>Null when the run cannot record.</summary>
    private readonly RecordingPlaces? places;

    /// <summary>Whether an episode is to be recorded. Null when the run cannot record.</summary>
    private readonly Func<SeriesEpisodeResult, bool>? matches;

    /// <summary>Recorded episodes have the probabilities of their moves.</summary>
    private readonly bool recordsProbabilities;

    /// <summary>By episode number. Null when the series had no saved result.</summary>
    private readonly BitArray? savedEpisodes;

    private readonly CancellationTokenSource episodesCancellation = new();
    private readonly WakeSignal saveSignal;

    /// <summary>Protects every field below. Held only for a moment, never while something is awaited.</summary>
    private readonly Lock gate = new();

    private readonly List<WaitingResult> waitingResults = [];
    private long waitingBytes;
    private int nextEpisode = 1;
    private int episodesWithoutOutcome;
    private int countedFailures;
    private int unsavedFailures;
    private long firstUnsavedFailureTime;
    private string? lastErrorCode;
    private long lastSaveTime;
    private TaskCompletionSource roomForResults = NewRoomSignal();

    private RunEndRequest endRequest;
    private bool stopOthers;
    private bool cancelled;
    private string? lostReason;
    private bool episodesEnding;
    private bool dropOutcomes;
    private bool ended;
    private Task episodesCancelling = Task.CompletedTask;

    private SeriesRun(
        Series series,
        WorldState? readyMap,
        IReadOnlyCollection<int> savedEpisodeNumbers,
        int savedRecordings,
        int failedEpisodesLimit,
        RecordingBuffer buffer,
        SeriesDatabase database,
        IEpisodeRunner episodeRunner,
        TimeProvider timeProvider,
        ILogger<SeriesRun> logger)
    {
        this.failedEpisodesLimit = failedEpisodesLimit;
        bufferBytes = buffer.Bytes;
        this.database = database;
        this.episodeRunner = episodeRunner;
        this.timeProvider = timeProvider;
        this.logger = logger;

        SeriesId = series.Id;
        settings = series.Settings;
        seed = series.Seed;
        threads = series.UsedThreads ?? throw new ArgumentException("The series was not started.", nameof(series));
        episodeSetup = new EpisodeSetup
        {
            Seed = 0,
            Map = settings.Map,
            InitialState = readyMap,
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = settings.ActorBrain,
            Enemies = settings.Enemies,
        };

        if (series.Recording is { } recording && recording.Maximum > savedRecordings)
        {
            places = new RecordingPlaces(recording.Maximum - savedRecordings);
            matches = RecordingFilter.ToExpression(recording).Compile();
            recordsProbabilities = recording.WithProbabilities;
        }

        episodesWithoutOutcome = settings.Episodes - savedEpisodeNumbers.Count;
        if (savedEpisodeNumbers.Count > 0)
        {
            savedEpisodes = new BitArray(settings.Episodes + 1);
            foreach (var number in savedEpisodeNumbers)
            {
                savedEpisodes[number] = true;
            }
        }

        saveSignal = new WakeSignal(timeProvider);
        lastSaveTime = timeProvider.GetTimestamp();
    }

    public QueueItemKind Kind => QueueItemKind.Series;

    public long Id => SeriesId;

    public long SeriesId { get; }

    /// <summary>Its result is always a <see cref="SeriesRunEnd"/>.</summary>
    public Task<QueueRunEnd> Completion { get; private set; } = null!;

    /// <param name="series">Was just saved as running.</param>
    /// <param name="readyMap">The map of all episodes. Null when they generate their own.</param>
    /// <param name="savedEpisodeNumbers">The episodes that are not run again.</param>
    /// <param name="savedRecordings">
    /// They have taken their places. Counted in the transaction that started the series.
    /// </param>
    /// <param name="loadModel">
    /// Called once, by the run, which disposes the model after its last episode. When it throws a
    /// <see cref="ModelUnreadableException"/> the series fails. Null with a brain that needs none.
    /// </param>
    /// <param name="loadEnemyModel">As the one of the hero.</param>
    public static SeriesRun Start(
        Series series,
        WorldState? readyMap,
        IReadOnlyCollection<int> savedEpisodeNumbers,
        int savedRecordings,
        int failedEpisodesLimit,
        RecordingBuffer buffer,
        SeriesDatabase database,
        IEpisodeRunner episodeRunner,
        TimeProvider timeProvider,
        ILogger<SeriesRun> logger,
        Func<ITrainedModel>? loadModel = null,
        Func<ITrainedModel>? loadEnemyModel = null)
    {
        var run = new SeriesRun(
            series,
            readyMap,
            savedEpisodeNumbers,
            savedRecordings,
            failedEpisodesLimit,
            buffer,
            database,
            episodeRunner,
            timeProvider,
            logger);
        run.Completion = Task.Run(() => run.RunAsync(loadModel, loadEnemyModel));
        return run;
    }

    /// <summary>Asks the run to end; finished results are saved. It can still end as completed or failed.</summary>
    /// <param name="others">Stop all other series in the last transaction too.</param>
    public void Stop(bool others)
    {
        lock (gate)
        {
            endRequest = RunEndRequest.Stop;
            stopOthers = others;
            EndEpisodes();
        }
    }

    /// <summary>Asks the run to end; finished results are saved. A command that came before counts more.</summary>
    public void Shutdown()
    {
        lock (gate)
        {
            if (endRequest == RunEndRequest.None)
            {
                endRequest = RunEndRequest.Shutdown;
            }

            EndEpisodes();
        }
    }

    public void Cancel()
    {
        lock (gate)
        {
            cancelled = true;
            DropOutcomes();
        }
    }

    public void LoseDatabase(string reason)
    {
        lock (gate)
        {
            lostReason ??= reason;
            DropOutcomes();
        }
    }

    /// <summary>The run calls it itself after its end; nobody else has to.</summary>
    public void Dispose() => episodesCancellation.Dispose();

    private async Task<QueueRunEnd> RunAsync(Func<ITrainedModel>? loadModel, Func<ITrainedModel>? loadEnemyModel)
    {
        LoadedModels? models = null;
        var episodes = Task.CompletedTask;
        try
        {
            models = new LoadedModels(loadModel, loadEnemyModel);
            episodeSetup = models.AddTo(episodeSetup);

            // Not Parallel.ForEachAsync: it throws when it is cancelled, while a stop is a normal end of a run. And it takes
            // the numbers from a source, so the pause while a full batch waits would have to be hidden in that source. Here
            // both are plain code: a loop pauses or ends in TakeEpisodeAsync.
            episodes = Task.WhenAll(Enumerable.Range(0, threads).Select(_ => Task.Run(RunEpisodesAsync)));
            await SaveProgressAsync(episodes);
            return await EndAsync();
        }
        catch (Exception exception)
        {
            lock (gate)
            {
                DropOutcomes();
            }

            await episodes.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (exception is DatabaseLostException)
            {
                throw;
            }

            return await EndByFaultAsync(exception);
        }
        finally
        {
            lock (gate)
            {
                ended = true;
            }

            // On every way to here all episodes have ended.
            models?.Dispose();
            _ = DisposeAfterCancellationAsync();
        }
    }

    private async Task RunEpisodesAsync()
    {
        try
        {
            while (await TakeEpisodeAsync() is { } number)
            {
                await RunEpisodeAsync(number);

                // Episodes are synchronous as long as the brain is. Without a pause the loops would keep their threads,
                // and requests, timers and saves would wait for one.
                await Task.Yield();
            }
        }
        catch
        {
            // A fault outside of an episode: the other loops must not go on.
            lock (gate)
            {
                DropOutcomes();
            }

            throw;
        }
    }

    /// <summary>The next episode without a saved result, null when no episode may start any more.</summary>
    private async ValueTask<int?> TakeEpisodeAsync()
    {
        while (true)
        {
            Task room;
            lock (gate)
            {
                if (episodesEnding)
                {
                    return null;
                }

                while (nextEpisode <= settings.Episodes && savedEpisodes?[nextEpisode] == true)
                {
                    nextEpisode++;
                }

                // Before the check for room: the last save waits until all loops have ended.
                if (nextEpisode > settings.Episodes)
                {
                    return null;
                }

                if (!FullBatchWaits)
                {
                    return nextEpisode++;
                }

                room = roomForResults.Task;
            }

            await room;
        }
    }

    private async Task RunEpisodeAsync(int number)
    {
        using var scope = logger.BeginEpisode(SeriesId, number);
        var recorder = places is { AnyFree: true } ? new EpisodeRecorder(places) : null;
        var setup = episodeSetup with
        {
            Seed = EpisodeSeed.Derive(seed, number),

            // Nobody would see those of an episode that is not recorded.
            WithProbabilities = recorder is not null && recordsProbabilities,
        };
        EpisodeResult result;
        try
        {
            result = await episodeRunner.RunAsync(
                setup, recorder ?? (IEpisodeListener)IgnoringListener.Instance, episodesCancellation.Token);
        }
        catch (OperationCanceledException) when (episodesCancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            if (CountFailure(exception))
            {
                logger.EpisodeFailed(exception, number, SeriesId, setup.Seed, settings);
            }

            return;
        }

        var seriesResult = new SeriesEpisodeResult(
            SeriesId,
            number,
            result.Outcome,
            result.CaughtByNumber,
            result.Turns,
            result.Steps,
            result.AllSteps,
            result.BlockedSteps,
            result.ShortestPath,
            result.WalkedIntoEnemy,
            result.EnemyStepsBlockedByEnemy);

        // Outside the lock: a long recording takes a while.
        var recording = recorder is not null && matches!(seriesResult) ? recorder.Write() : null;
        AddResult(seriesResult, recording);
    }

    /// <param name="recording">Its JSON, dropped when the last place was taken meanwhile. Null: not recorded.</param>
    private void AddResult(SeriesEpisodeResult result, byte[]? recording)
    {
        lock (gate)
        {
            if (dropOutcomes)
            {
                return;
            }

            // The one moment that decides which episodes are recorded.
            if (recording is not null && !places!.TryTake())
            {
                recording = null;
            }

            waitingResults.Add(new WaitingResult(result, recording, timeProvider.GetTimestamp()));
            waitingBytes += recording?.Length ?? 0;
            episodesWithoutOutcome--;
            if (waitingResults.Count == 1 || FullBatchWaits || episodesWithoutOutcome == 0)
            {
                saveSignal.Set();
            }
        }
    }

    /// <summary>False when the failure does not count, because the run is already ending for another reason.</summary>
    private bool CountFailure(Exception exception)
    {
        lock (gate)
        {
            if (dropOutcomes || countedFailures >= failedEpisodesLimit)
            {
                return false;
            }

            if (unsavedFailures == 0)
            {
                firstUnsavedFailureTime = timeProvider.GetTimestamp();
            }

            unsavedFailures++;
            countedFailures++;
            lastErrorCode = (exception as AppException)?.Code ?? ErrorCodes.Unexpected;
            episodesWithoutOutcome--;
            if (countedFailures == failedEpisodesLimit)
            {
                EndEpisodes();
            }

            saveSignal.Set();
            return true;
        }
    }

    /// <summary>Saves while episodes run. Returns when all have ended and at most one batch is left.</summary>
    private async Task SaveProgressAsync(Task episodes)
    {
        while (true)
        {
            TimeSpan wait;
            Batch? batch = null;
            lock (gate)
            {
                // The last outcomes are left for the last transaction, which has the new state too.
                if (episodesEnding || episodesWithoutOutcome == 0)
                {
                    break;
                }

                wait = GetTimeToNextSave();
                if (wait <= TimeSpan.Zero)
                {
                    batch = TakeBatch();
                }
            }

            if (batch is null)
            {
                await saveSignal.WaitAsync(wait);
            }
            else
            {
                await SaveAsync(batch);
            }
        }

        await episodes;
        while (TakeFullBatch() is { } batch)
        {
            await SaveAsync(batch);
        }
    }

    /// <summary>
    /// Then a save starts at once and no new episode starts. Agrees with <see cref="CountBatch"/>. Called under the lock.
    /// </summary>
    private bool FullBatchWaits => waitingResults.Count >= BatchSize || waitingBytes >= bufferBytes;

    /// <summary>
    /// The number of results in the next batch. It takes them in their order up to the one that makes it full, so at least
    /// one when any waits. Called under the lock.
    /// </summary>
    private int CountBatch()
    {
        if (waitingBytes < bufferBytes)
        {
            return Math.Min(waitingResults.Count, BatchSize);
        }

        // The waiting ones have enough bytes, so the loop ends before the list does.
        var count = 0;
        for (long bytes = 0; count < BatchSize && bytes < bufferBytes; count++)
        {
            bytes += waitingResults[count].Recording?.Length ?? 0;
        }

        return count;
    }

    private TimeSpan GetTimeToNextSave()
    {
        if (FullBatchWaits)
        {
            return TimeSpan.Zero;
        }

        var now = timeProvider.GetTimestamp();
        var wait = SaveInterval - timeProvider.GetElapsedTime(lastSaveTime, now);
        if (waitingResults.Count > 0)
        {
            wait = Min(wait, OutcomeLimit - timeProvider.GetElapsedTime(waitingResults[0].Time, now));
        }

        if (unsavedFailures > 0)
        {
            wait = Min(wait, OutcomeLimit - timeProvider.GetElapsedTime(firstUnsavedFailureTime, now));
        }

        return wait;
    }

    /// <summary>Null when the last transaction can take all the rest.</summary>
    private Batch? TakeFullBatch()
    {
        lock (gate)
        {
            return CountBatch() < waitingResults.Count ? TakeBatch() : null;
        }
    }

    /// <summary>Called under the lock.</summary>
    private Batch TakeBatch()
    {
        var now = timeProvider.GetTimestamp();
        var saved = timeProvider.GetUtcNow();
        var results = new SeriesEpisodeResult[CountBatch()];
        var recordings = new List<SavedRecording>();
        for (var index = 0; index < results.Length; index++)
        {
            var (result, recording, _) = waitingResults[index];
            results[index] = result;
            if (recording is not null)
            {
                recordings.Add(new SavedRecording(
                    SeriesId, result.Number, RecordingFormat.RecordingVersion, saved, recording));
                waitingBytes -= recording.Length;
            }
        }

        var batch = new Batch(
            results, recordings, unsavedFailures, lastErrorCode, timeProvider.GetElapsedTime(lastSaveTime, now));
        waitingResults.RemoveRange(0, results.Length);
        unsavedFailures = 0;
        lastSaveTime = now;
        OpenRoom();
        return batch;
    }

    private async Task SaveAsync(Batch batch) => await database.ChangeAsync(async (unitOfWork, token) =>
    {
        var series = await LoadAsync(unitOfWork, token);
        Add(batch, series, unitOfWork);
        return series;
    });

    /// <summary>The one place where the end of a run is decided: the request here, the state in the domain.</summary>
    private async Task<SeriesRunEnd> EndAsync()
    {
        Batch batch;
        RunEndRequest request;
        bool withOthers;
        lock (gate)
        {
            ThrowIfLost();
            if (cancelled)
            {
                return new SeriesRunEnd(SeriesState.Running, OthersStopped: false);
            }

            // A request that comes later changes nothing; it finds the series as it is saved now.
            request = endRequest;
            withOthers = stopOthers;
            batch = TakeBatch();
        }

        var now = timeProvider.GetUtcNow();
        var (saved, others) = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            var series = await LoadAsync(unitOfWork, token);
            Add(batch, series, unitOfWork);
            series.EndRun(request, failedEpisodesLimit, now);
            var stopped = withOthers ? await StopOthersAsync(unitOfWork, token) : [];
            return (series, stopped);
        });

        logger.RunEnded(saved);
        foreach (var other in others)
        {
            logger.Stopped(other);
        }

        return new SeriesRunEnd(saved.State, withOthers);
    }

    private async Task<SeriesRunEnd> EndByFaultAsync(Exception fault)
    {
        try
        {
            lock (gate)
            {
                ThrowIfLost();
            }

            var now = timeProvider.GetUtcNow();
            var failed = await database.ChangeAsync(async (unitOfWork, token) =>
            {
                var series = await LoadAsync(unitOfWork, token);
                if (fault is ModelUnreadableException)
                {
                    series.EndByUnreadableModel(now);
                }
                else
                {
                    series.EndByWorkerFault(now);
                }

                return series;
            });
            logger.RunEnded(failed, fault);
            return new SeriesRunEnd(failed.State, OthersStopped: false);
        }
        catch (Exception exception)
        {
            logger.FaultNotSaved(fault, SeriesId);
            if (exception is DatabaseLostException)
            {
                throw;
            }

            // Whatever the reason is: only the recovery can bring a series without a run out of its state.
            throw new DatabaseLostException(
                $"the failure of series {SeriesId} could not be saved ({exception.GetType().Name})");
        }
    }

    private async Task<Series> LoadAsync(ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken) =>
        await unitOfWork.FindAsync(SeriesId, cancellationToken)
            ?? throw new InvalidOperationException($"Series {SeriesId} has a run, but it is not in the database.");

    private static void Add(Batch batch, Series series, ISeriesUnitOfWork unitOfWork)
    {
        series.AddProgress(batch.Results, batch.Failures, batch.LastErrorCode, batch.Elapsed);
        unitOfWork.AddResults(batch.Results);
        unitOfWork.AddRecordings(batch.Recordings);
    }

    private static async Task<IReadOnlyList<Series>> StopOthersAsync(
        ISeriesUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        var others = await unitOfWork.GetByStatesAsync(
            [SeriesState.Queued, SeriesState.Interrupted], cancellationToken);
        foreach (var other in others)
        {
            other.Stop();
        }

        return others;
    }

    /// <summary>No episode starts any more and the running ones are cancelled. Called under the lock.</summary>
    private void EndEpisodes()
    {
        if (episodesEnding || ended)
        {
            return;
        }

        episodesEnding = true;
        OpenRoom();
        saveSignal.Set();

        // Async, so that no callback of a brain runs here.
        episodesCancelling = episodesCancellation.CancelAsync();
    }

    /// <summary>Forgets what is not saved and ends the episodes. Called under the lock.</summary>
    private void DropOutcomes()
    {
        dropOutcomes = true;
        waitingResults.Clear();
        waitingBytes = 0;
        unsavedFailures = 0;
        EndEpisodes();
    }

    /// <summary>Lets the loops look again whether they can go on. Called under the lock.</summary>
    private void OpenRoom()
    {
        roomForResults.TrySetResult();
        roomForResults = NewRoomSignal();
    }

    private void ThrowIfLost()
    {
        if (lostReason is not null)
        {
            throw new DatabaseLostException(lostReason);
        }
    }

    /// <summary>Not awaited by the run: a callback of a brain could take long.</summary>
    private async Task DisposeAfterCancellationAsync()
    {
        await episodesCancelling.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Dispose();
    }

    private static TaskCompletionSource NewRoomSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TimeSpan Min(TimeSpan first, TimeSpan second) => first < second ? first : second;

    /// <param name="Recording">Has a place. Null when the episode is not recorded.</param>
    private readonly record struct WaitingResult(SeriesEpisodeResult Result, byte[]? Recording, long Time);

    /// <summary>What one transaction saves.</summary>
    /// <param name="Elapsed">The running time since the batch before.</param>
    private sealed record Batch(
        IReadOnlyCollection<SeriesEpisodeResult> Results,
        IReadOnlyCollection<SavedRecording> Recordings,
        int Failures,
        string? LastErrorCode,
        TimeSpan Elapsed);

    /// <summary>For an episode that is not recorded.</summary>
    private sealed class IgnoringListener : IEpisodeListener
    {
        public static readonly IgnoringListener Instance = new();

        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
