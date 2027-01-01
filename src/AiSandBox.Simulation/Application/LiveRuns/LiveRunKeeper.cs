using System.Diagnostics;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.LiveRuns;

/// <summary>
/// Plays the live run and keeps it in memory, at most one. One that has ended is dropped when another one starts, when it is
/// cancelled, or when nobody has read it for <see cref="KeepTime"/>.
/// </summary>
internal sealed class LiveRunKeeper(
    IEpisodeRunner episodeRunner,
    ILiveRunIds ids,
    TimeProvider timeProvider,
    ILogger<LiveRunKeeper> logger) : IDisposable
{
    internal static readonly TimeSpan KeepTime = TimeSpan.FromMinutes(10);

    /// <summary>Protects the fields below and those of the entry. Held only for a moment, never while something is awaited.</summary>
    private readonly Lock gate = new();

    /// <summary>Null when nothing is kept. A running one is never replaced.</summary>
    private Entry? kept;

    private bool closed;

    /// <summary>
    /// The ids of all models that were deleted since the start of Host; they are never used again. Not only a mark at the kept
    /// live run: the model can be deleted between the read of its file and the start.
    /// </summary>
    private readonly HashSet<long> deletedModels = [];

    /// <summary>Returns the id without waiting for the episode.</summary>
    /// <param name="settings">Of the episode.</param>
    /// <param name="seed">Of the live run.</param>
    /// <param name="model">Of the hero. Null with a brain that needs none.</param>
    /// <param name="enemyModel">As the one of the hero.</param>
    /// <exception cref="InvalidEpisodeSetupException">A setting is outside its limits.</exception>
    /// <exception cref="LiveRunStateException">Another one is running.</exception>
    public Guid Start(
        LiveRunSettings settings, long seed, LiveRunModel? model = null, LiveRunModel? enemyModel = null)
    {
        var (map, amount) = EnemyRules.Calculate(settings.Map, settings.EnemyAmount);
        var setup = EpisodeSetupValidator.Validate(new EpisodeSetup
        {
            Seed = EpisodeSeed.Derive(seed, number: 1),
            Map = map,
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = settings.ActorBrain,
            Enemies = settings.Enemies,
            WithProbabilities = true,
        });
        (map, var enemies) = EnemyRules.ToSaved(map, settings.Enemies);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            if (kept is { State: LiveRunState.Running } running)
            {
                throw new LiveRunStateException(running.Id, running.State);
            }

            if (kept is not null)
            {
                Forget(kept);
            }

            var entry = new Entry(
                gate,
                ids.Create(),
                settings with { Map = map, EnemyAmount = amount, Enemies = enemies },
                seed,
                model?.Name,
                enemyModel?.Name);

            // On another thread: nothing of the episode runs under the lock. The trace of the request goes with it.
            entry.Completion = Task.Run(
                () => RunAsync(entry, setup with { Enemies = enemies }, model?.Load, enemyModel?.Load),
                CancellationToken.None);
            kept = entry;
            return entry.Id;
        }
    }

    /// <summary>Cancels the episode, waits for its end and then looks how it has ended.</summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="LiveRunStateException">It has ended before, or now in another way.</exception>
    public async Task StopAsync(Guid id, CancellationToken cancellationToken)
    {
        Entry entry;
        lock (gate)
        {
            entry = Find(id);
            if (entry.State != LiveRunState.Running)
            {
                throw new LiveRunStateException(id, entry.State);
            }

            entry.Cancel();
        }

        // Not looked up again after the waiting: by then another one can have taken its place.
        await entry.Completion.WaitAsync(cancellationToken);
        if (entry.State != LiveRunState.Stopped)
        {
            throw new LiveRunStateException(id, entry.State);
        }
    }

    /// <summary>
    /// Forgets the live run. A running one is kept until its episode has ended, however it ends, and counts as running until
    /// then.
    /// </summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="cancellationToken">Ends only the waiting. The live run is forgotten all the same.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    public async Task CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        Entry entry;
        bool isRunning;
        lock (gate)
        {
            entry = Find(id);
            isRunning = entry.State == LiveRunState.Running;
            if (isRunning)
            {
                entry.IsGivenUp = true;
                entry.Cancel();
            }
            else
            {
                Forget(entry);
            }
        }

        if (isRunning)
        {
            // The end of the episode forgets it, see RunAsync.
            await entry.Completion.WaitAsync(cancellationToken);
            return;
        }

        using var scope = logger.BeginLiveRun(id);
        logger.LiveRunCancelled(id);
    }

    /// <summary>Cancels a running episode and waits for its end. Nothing can be started after it.</summary>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    public async Task ShutDownAsync(CancellationToken cancellationToken)
    {
        if (Close() is { } running)
        {
            await running.Completion.WaitAsync(cancellationToken);
        }
    }

    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    public LiveRun Get(Guid id)
    {
        lock (gate)
        {
            return ToLiveRun(Read(Find(id)));
        }
    }

    /// <summary>Null when nothing is kept.</summary>
    public LiveRun? FindCurrent()
    {
        lock (gate)
        {
            return FindKept() is { } entry ? ToLiveRun(Read(entry)) : null;
        }
    }

    /// <summary>The initial state and the steps until now. Null when there is no initial state, or not yet.</summary>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    public ViewedEpisode? FindEpisode(Guid id)
    {
        lock (gate)
        {
            return Read(Find(id)).Episode;
        }
    }

    /// <summary>What a series needs to play the same episode.</summary>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="LiveRunStateException">It is not completed.</exception>
    public (LiveRunSettings Settings, long Seed) GetCompleted(Guid id)
    {
        lock (gate)
        {
            var entry = Find(id);
            return entry.State == LiveRunState.Completed
                ? (entry.Settings, entry.Seed)
                : throw new LiveRunStateException(id, entry.State);
        }
    }

    /// <summary>The training of this model is deleted. A live run that plays with it goes on.</summary>
    public void NoticeDeletedModel(long modelId)
    {
        lock (gate)
        {
            deletedModels.Add(modelId);
        }
    }

    public void Dispose()
    {
        Close();
        lock (gate)
        {
            if (kept is not null)
            {
                Forget(kept);
            }
        }
    }

    /// <summary>Returns the live run that was running.</summary>
    private Entry? Close()
    {
        lock (gate)
        {
            closed = true;
            if (kept is not { State: LiveRunState.Running } running)
            {
                return null;
            }

            running.Cancel();
            return running;
        }
    }

    private async Task RunAsync(
        Entry entry, EpisodeSetup setup, Func<ITrainedModel>? loadModel, Func<ITrainedModel>? loadEnemyModel)
    {
        using var scope = logger.BeginLiveRun(entry.Id);
        logger.LiveRunStarted(entry.Id, entry.Settings, entry.Seed);

        // Written to the log before anybody can see the end.
        var state = LiveRunState.Completed;
        EpisodeResult? result = null;
        LiveRunFailure? failure = null;
        LoadedModels? models = null;
        try
        {
            models = new LoadedModels(loadModel, loadEnemyModel);
            result = await episodeRunner.RunAsync(models.AddTo(setup), entry, entry.Token);
            logger.LiveRunCompleted(entry.Id, result.Outcome, result.Turns, result.Steps, result.AllSteps);
        }
        catch (OperationCanceledException) when (entry.Token.IsCancellationRequested)
        {
            state = LiveRunState.Stopped;
            logger.LiveRunStopped(entry.Id, entry.AllSteps);
        }
        catch (Exception exception)
        {
            state = LiveRunState.Failed;

            // The logger takes the TraceId from the same place.
            failure = new LiveRunFailure(
                (exception as AppException)?.Code ?? ErrorCodes.Unexpected,
                entry.AllSteps + 1,
                Activity.Current?.TraceId.ToHexString());
            logger.LiveRunFailed(exception, entry.Id, failure.Step, entry.Seed, entry.Settings);
        }
        finally
        {
            models?.Dispose();
        }

        bool isGivenUp;
        lock (gate)
        {
            entry.End(state, result, failure);
            isGivenUp = entry.IsGivenUp;
            if (kept == entry && isGivenUp)
            {
                Forget(entry);
            }
            else if (kept == entry)
            {
                entry.LastUse = timeProvider.GetTimestamp();
                entry.Expiry = StartTimer(entry, KeepTime);
            }
        }

        if (isGivenUp)
        {
            logger.LiveRunCancelled(entry.Id);
        }

        // Nobody cancels it any more.
        _ = entry.DisposeAfterCancellationAsync();
    }

    /// <summary>Called under the lock.</summary>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    private Entry Find(Guid id) =>
        FindKept() is { } entry && entry.Id == id ? entry : throw new LiveRunNotFoundException(id);

    /// <summary>Null also when the time of the kept one is over and only its timer has not fired yet. Called under the lock.</summary>
    private Entry? FindKept()
    {
        if (kept is { State: not LiveRunState.Running } ended && GetTimeLeft(ended) <= TimeSpan.Zero)
        {
            Forget(ended);
        }

        return kept;
    }

    /// <summary>Called under the lock.</summary>
    private LiveRun ToLiveRun(Entry entry)
    {
        return entry.ToLiveRun(IsDeleted(entry.Settings.ModelId), IsDeleted(entry.Settings.Enemies.ModelId));

        bool IsDeleted(long? modelId) => modelId is { } id && deletedModels.Contains(id);
    }

    /// <summary>Notes the read. Before the end it has no effect: the end is later. Called under the lock.</summary>
    private Entry Read(Entry entry)
    {
        entry.LastUse = timeProvider.GetTimestamp();
        return entry;
    }

    /// <summary>
    /// A single timer: when the live run was read in the meantime, it is followed by one for the rest of the time.
    /// </summary>
    private ITimer StartTimer(Entry entry, TimeSpan dueTime) =>
        timeProvider.CreateTimer(_ => Expire(entry), null, dueTime, Timeout.InfiniteTimeSpan);

    private void Expire(Entry entry)
    {
        lock (gate)
        {
            if (kept != entry)
            {
                return;
            }

            var left = GetTimeLeft(entry);
            if (left <= TimeSpan.Zero)
            {
                Forget(entry);
                return;
            }

            entry.Expiry?.Dispose();
            entry.Expiry = StartTimer(entry, left);
        }
    }

    private TimeSpan GetTimeLeft(Entry entry) => KeepTime - timeProvider.GetElapsedTime(entry.LastUse);

    /// <summary>Called under the lock with the kept one.</summary>
    private void Forget(Entry entry)
    {
        entry.Expiry?.Dispose();
        entry.Expiry = null;
        kept = null;
    }

    /// <summary>One live run. As the listener of its episode it is called only by the thread that plays it.</summary>
    /// <param name="gate">The lock of the keeper.</param>
    /// <param name="modelName">Of the hero. Null without a model.</param>
    /// <param name="enemyModelName">Of the enemies.</param>
    private sealed class Entry(
        Lock gate, Guid id, LiveRunSettings settings, long seed, string? modelName, string? enemyModelName)
        : IEpisodeListener, IDisposable
    {
        private readonly CancellationTokenSource cancellation = new();
        private Task cancelling = Task.CompletedTask;
        private int lastTurn;
        private EpisodeResult? result;
        private LiveRunFailure? failure;

        public Guid Id => id;

        public LiveRunSettings Settings => settings;

        public long Seed => seed;

        /// <summary>Changes once, and before <see cref="Completion"/> ends.</summary>
        public LiveRunState State { get; private set; } = LiveRunState.Running;

        /// <summary>Null until there is an initial state.</summary>
        public ViewedEpisode? Episode { get; private set; }

        /// <summary>The steps of all actors until now.</summary>
        public int AllSteps => Episode?.Total ?? 0;

        /// <summary>Ends after the end of the episode was decided. Never fails.</summary>
        public Task Completion { get; set; } = null!;

        /// <summary>Cancelled while it was running: forgotten at its end. Used under the lock.</summary>
        public bool IsGivenUp { get; set; }

        /// <summary>The end or the last read after it.</summary>
        public long LastUse { get; set; }

        /// <summary>Null while it is running.</summary>
        public ITimer? Expiry { get; set; }

        /// <summary>Ends the episode.</summary>
        public CancellationToken Token => cancellation.Token;

        public LiveRun ToLiveRun(bool isModelDeleted, bool isEnemyModelDeleted)
        {
            var (allSteps, stepsOfHero) = Episode?.Counts ?? (0, 0);
            return new LiveRun
            {
                Id = id,
                State = State,
                Settings = settings,
                Model = settings.ModelId is null ? null : new UsedModel(modelName, isModelDeleted),
                EnemyModel = settings.Enemies.ModelId is null
                    ? null
                    : new UsedModel(enemyModelName, isEnemyModelDeleted),
                Seed = seed,
                Steps = stepsOfHero,
                AllSteps = allSteps,
                Turns = State == LiveRunState.Running ? null : lastTurn,
                Outcome = result?.Outcome,
                CaughtBy = result?.CaughtByNumber,
                Failure = failure,
            };
        }

        /// <summary>Only while it is running. Called under the lock.</summary>
        public void Cancel()
        {
            if (!cancellation.IsCancellationRequested)
            {
                // Async, so that no callback of a brain runs here.
                cancelling = cancellation.CancelAsync();
            }
        }

        /// <summary>Called once, under the lock.</summary>
        /// <param name="state">The last one.</param>
        /// <param name="episodeResult">Only when it is completed.</param>
        /// <param name="liveRunFailure">Only when it is failed.</param>
        public void End(LiveRunState state, EpisodeResult? episodeResult, LiveRunFailure? liveRunFailure)
        {
            State = state;
            result = episodeResult;
            failure = liveRunFailure;
        }

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            var episode = new ViewedEpisode(
                initialState,
                settings.VisionRadius,
                settings.Enemies.VisionRadius,
                settings.ActorBrain,
                settings.Enemies.Brain);
            lock (gate)
            {
                Episode = episode;
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Episode!.Append(episodeStep);

            // Shown only after the end, which is set under the lock.
            lastTurn = episodeStep.Turn;
            return ValueTask.CompletedTask;
        }

        /// <summary>Not awaited by the live run: a callback of a brain could take long.</summary>
        public async Task DisposeAfterCancellationAsync()
        {
            await cancelling.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            Dispose();
        }

        public void Dispose() => cancellation.Dispose();
    }
}
