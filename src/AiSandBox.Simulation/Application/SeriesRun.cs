using System.Collections;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// One run of a series that was saved as running: its episodes, the results that are not saved yet, and the saves up to
/// the last one. Never takes the lock of <see cref="SeriesCoordinator"/>, because a command holds it while it waits for
/// the end of the run.
/// </summary>
internal sealed class SeriesRun : IDisposable
{
    /// <summary>The most results of one save, and the number of waiting results at which no new episode starts.</summary>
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
    private readonly EpisodeSetup episodeSetup;
    private readonly int threads;
    private readonly int failedEpisodesLimit;

    /// <summary>By episode number. Null when the series had no saved result.</summary>
    private readonly BitArray? savedEpisodes;

    private readonly CancellationTokenSource episodesCancellation = new();
    private readonly WakeSignal saveSignal;

    /// <summary>Protects every field below. Held only for a moment, never while something is awaited.</summary>
    private readonly Lock gate = new();

    private readonly List<WaitingResult> waitingResults = [];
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
        IReadOnlyCollection<int> savedEpisodeNumbers,
        int failedEpisodesLimit,
        SeriesDatabase database,
        IEpisodeRunner episodeRunner,
        TimeProvider timeProvider,
        ILogger<SeriesRun> logger)
    {
        this.failedEpisodesLimit = failedEpisodesLimit;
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
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            ActorBrain = settings.ActorBrain,
        };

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

    public long SeriesId { get; }

    /// <summary>
    /// Ends when no episode runs any more and the end is saved. The only exception is
    /// <see cref="DatabaseLostException"/>: then everything unsaved was dropped.
    /// </summary>
    public Task<SeriesRunEnd> Completion { get; private set; } = null!;

    /// <param name="series">Was just saved as running.</param>
    /// <param name="savedEpisodeNumbers">The episodes that are not run again.</param>
    public static SeriesRun Start(
        Series series,
        IReadOnlyCollection<int> savedEpisodeNumbers,
        int failedEpisodesLimit,
        SeriesDatabase database,
        IEpisodeRunner episodeRunner,
        TimeProvider timeProvider,
        ILogger<SeriesRun> logger)
    {
        var run = new SeriesRun(
            series, savedEpisodeNumbers, failedEpisodesLimit, database, episodeRunner, timeProvider, logger);
        run.Completion = Task.Run(run.RunAsync);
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

    /// <summary>Asks the run to end without another save, because the series will be deleted.</summary>
    public void Cancel()
    {
        lock (gate)
        {
            cancelled = true;
            DropOutcomes();
        }
    }

    /// <summary>Somebody else noticed that the database is lost.</summary>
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

    private async Task<SeriesRunEnd> RunAsync()
    {
        // Not Parallel.ForEachAsync: it throws when it is cancelled, while a stop is a normal end of a run. And it takes
        // the numbers from a source, so the pause while 1,000 results wait would have to be hidden in that source. Here
        // both are plain code: a loop pauses or ends in TakeEpisodeAsync.
        var episodes = Task.WhenAll(Enumerable.Range(0, threads).Select(_ => Task.Run(RunEpisodesAsync)));
        try
        {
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

                if (waitingResults.Count < BatchSize)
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
        var setup = episodeSetup with { Seed = EpisodeSeed.Derive(seed, number) };
        EpisodeResult result;
        try
        {
            result = await episodeRunner.RunAsync(setup, IgnoringListener.Instance, episodesCancellation.Token);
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

        AddResult(new SeriesEpisodeResult(
            SeriesId, number, result.Outcome, result.Turns, result.Steps, result.BlockedSteps, result.ShortestPath));
    }

    private void AddResult(SeriesEpisodeResult result)
    {
        lock (gate)
        {
            if (dropOutcomes)
            {
                return;
            }

            waitingResults.Add(new WaitingResult(result, timeProvider.GetTimestamp()));
            episodesWithoutOutcome--;
            if (waitingResults.Count is 1 or BatchSize || episodesWithoutOutcome == 0)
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

    private TimeSpan GetTimeToNextSave()
    {
        if (waitingResults.Count >= BatchSize)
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
            return waitingResults.Count > BatchSize ? TakeBatch() : null;
        }
    }

    /// <summary>Called under the lock.</summary>
    private Batch TakeBatch()
    {
        var now = timeProvider.GetTimestamp();
        var count = Math.Min(waitingResults.Count, BatchSize);
        var results = new SeriesEpisodeResult[count];
        for (var index = 0; index < count; index++)
        {
            results[index] = waitingResults[index].Result;
        }

        var batch = new Batch(results, unsavedFailures, lastErrorCode, timeProvider.GetElapsedTime(lastSaveTime, now));
        waitingResults.RemoveRange(0, count);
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
                series.EndByWorkerFault(now);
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

    private readonly record struct WaitingResult(SeriesEpisodeResult Result, long Time);

    /// <summary>What one transaction saves.</summary>
    /// <param name="Elapsed">The running time since the batch before.</param>
    private sealed record Batch(
        IReadOnlyCollection<SeriesEpisodeResult> Results,
        int Failures,
        string? LastErrorCode,
        TimeSpan Elapsed);

    /// <summary>The steps of a series are not kept.</summary>
    private sealed class IgnoringListener : IEpisodeListener
    {
        public static readonly IgnoringListener Instance = new();

        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
