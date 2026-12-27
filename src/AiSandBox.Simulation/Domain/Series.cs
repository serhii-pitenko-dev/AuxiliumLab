using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Many episodes with the same settings. Has the counters and every change of <see cref="SeriesState"/>. A command that
/// the state does not allow is a <see cref="SeriesStateException"/>; a wrong call of the worker is a fault of the program
/// (<see cref="InvalidOperationException"/>).
/// </summary>
internal sealed class Series
{
    /// <summary>For EF Core.</summary>
    private Series()
    {
    }

    /// <summary>Given by the database when the series is saved for the first time.</summary>
    public long Id { get; private set; }

    /// <summary>Unique. Null when the start had none.</summary>
    public string? RequestKey { get; private set; }

    public SeriesSettings Settings { get; private set; } = null!;

    /// <summary>Where the map of all episodes comes from. Null when every episode generates its own.</summary>
    public ReadyMapSource? ReadyMap { get; private set; }

    /// <summary>Null when nothing is recorded.</summary>
    public RecordingSettings? Recording { get; private set; }

    public long Seed { get; private set; }

    /// <summary>The number from the last request that had one. Null when no request had one.</summary>
    public int? RequestedThreads { get; private set; }

    /// <summary>The number really used by the latest run. Null until the series has started since it was queued.</summary>
    public int? UsedThreads { get; private set; }

    public SeriesState State { get; private set; }

    /// <summary>The queued series with the lowest number is the next one.</summary>
    public long QueuePosition { get; private set; }

    /// <summary>Saved results with <see cref="EpisodeOutcome.ExitReached"/>.</summary>
    public int Won { get; private set; }

    /// <summary>Saved results with every other outcome.</summary>
    public int Lost { get; private set; }

    /// <summary>Failed episodes since the series was started or resumed last.</summary>
    public int Failed { get; private set; }

    /// <summary>Over all runs, up to the last save.</summary>
    public TimeSpan RunningTime { get; private set; }

    /// <summary>Episodes that ended in the latest run, also the failed ones.</summary>
    public int LatestRunEpisodes { get; private set; }

    public TimeSpan LatestRunTime { get; private set; }

    public DateTimeOffset Created { get; private set; }

    public DateTimeOffset? FirstStarted { get; private set; }

    public DateTimeOffset? Ended { get; private set; }

    public SeriesFailureReason? FailureReason { get; private set; }

    /// <summary>The error code of the last counted failed episode.</summary>
    public string? LastErrorCode { get; private set; }

    /// <summary>The last name of the model of the hero. Null as long as the model exists, and without one.</summary>
    public string? DeletedModelName { get; private set; }

    /// <summary>As <see cref="DeletedModelName"/>, of the enemies.</summary>
    public string? DeletedEnemyModelName { get; private set; }

    /// <summary>It will not play any more.</summary>
    public bool HasEnded => State is SeriesState.Completed or SeriesState.Failed;

    /// <summary>Episodes without a saved result that have not failed since the last start or resume.</summary>
    public int Left => Settings.Episodes - Won - Lost - Failed;

    /// <summary>A new series, queued.</summary>
    /// <param name="readyMap">Null: <see cref="SeriesSettings.Map"/> has the settings of generated maps.</param>
    /// <param name="recording">Null: nothing is recorded.</param>
    /// <param name="queuePosition">Behind all other series.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting, the number of threads or the length of the request key is outside its limits, there is not exactly one
    /// source of the maps, or the model does not fit to the brain.
    /// </exception>
    public static Series Create(
        SeriesSettings settings,
        ReadyMap? readyMap,
        RecordingSettings? recording,
        long seed,
        int? threads,
        ProcessorCount processors,
        long queuePosition,
        DateTimeOffset now,
        string? requestKey = null)
    {
        EpisodeSetupValidator.CheckLimits(
            nameof(SeriesSettings.Episodes), settings.Episodes, SeriesLimits.MinEpisodes, SeriesLimits.MaxEpisodes);
        var (map, amount) = GetMap(settings);
        EpisodeSetupValidator.Validate(new EpisodeSetup
        {
            Seed = seed,
            Map = map,
            InitialState = readyMap?.State,
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = settings.ActorBrain,
            Enemies = settings.Enemies,
        });
        ModelChoice.Check(settings.ActorBrain, settings.ModelId, settings.Enemies);
        if (recording is not null)
        {
            RecordingFilter.Check(recording);
        }

        CheckThreads(threads, processors);
        if (requestKey is not null)
        {
            EpisodeSetupValidator.CheckLimits(
                nameof(StartSeriesCommand.RequestKey),
                requestKey.Length,
                SeriesLimits.MinRequestKeyLength,
                SeriesLimits.MaxRequestKeyLength);
        }

        var enemies = settings.Enemies;
        if (map is not null)
        {
            (map, enemies) = EnemyRules.ToSaved(map, enemies);
        }
        else if (readyMap!.Source.EnemyCount == 0)
        {
            enemies = new EnemySettings();
        }

        return new Series
        {
            RequestKey = requestKey,
            Settings = settings with { Map = map, EnemyAmount = amount, Enemies = enemies },
            ReadyMap = readyMap?.Source,
            Recording = recording,
            Seed = seed,
            RequestedThreads = threads,
            State = SeriesState.Queued,
            QueuePosition = queuePosition,
            Created = now,
        };
    }

    /// <summary>The worker starts a run of the queued series.</summary>
    public void Start(int threads, DateTimeOffset now)
    {
        Require(SeriesState.Queued);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, SeriesLimits.MinThreads);
        State = SeriesState.Running;
        UsedThreads = threads;
        FirstStarted ??= now;
        LatestRunEpisodes = 0;
        LatestRunTime = TimeSpan.Zero;
    }

    /// <summary>Counts what happened in the run since the last call. Saved together with the results.</summary>
    /// <param name="results">The results that are saved with it.</param>
    /// <param name="failures">Counted failed episodes.</param>
    /// <param name="lastErrorCode">The error code of the last one of them; ignored without failures.</param>
    /// <param name="elapsed">The running time since the last call.</param>
    public void AddProgress(
        IReadOnlyCollection<SeriesEpisodeResult> results,
        int failures,
        string? lastErrorCode,
        TimeSpan elapsed)
    {
        Require(SeriesState.Running);
        ArgumentOutOfRangeException.ThrowIfNegative(failures);
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (results.Count + failures > Left)
        {
            throw new InvalidOperationException(
                $"Series {Id} has {Left} episodes left, but {results.Count} results and {failures} failures were added.");
        }

        var won = results.Count(result => result.Outcome == EpisodeOutcome.ExitReached);
        Won += won;
        Lost += results.Count - won;
        Failed += failures;
        if (failures > 0)
        {
            LastErrorCode = lastErrorCode;
        }

        RunningTime += elapsed;
        LatestRunEpisodes += results.Count + failures;
        LatestRunTime += elapsed;
    }

    /// <summary>
    /// Decides the state after a run whose episodes have all ended or were cancelled, and whose progress was added. What
    /// the episodes gave counts more than the request: a stop can come too late. After a shutdown the series stays
    /// <see cref="SeriesState.Running"/> and is interrupted by the next start of the worker.
    /// </summary>
    public void EndRun(RunEndRequest request, int failedEpisodesLimit, DateTimeOffset now)
    {
        Require(SeriesState.Running);
        if (Failed >= failedEpisodesLimit)
        {
            Fail(SeriesFailureReason.FailedEpisodesLimitReached, now);
        }
        else if (Left == 0 && Won + Lost == 0)
        {
            Fail(SeriesFailureReason.NoValidResult, now);
        }
        else if (Left == 0)
        {
            State = SeriesState.Completed;
            Ended = now;
        }
        else if (request == RunEndRequest.Stop)
        {
            State = SeriesState.Stopped;
        }
        else if (request != RunEndRequest.Shutdown)
        {
            throw new InvalidOperationException($"The run of series {Id} ended with {Left} episodes left.");
        }
    }

    /// <summary>The worker itself failed while it ran the series.</summary>
    public void EndByWorkerFault(DateTimeOffset now)
    {
        Require(SeriesState.Running);
        Fail(SeriesFailureReason.WorkerFault, now);
    }

    /// <summary>It is the turn of the series, but its saved ready map cannot be read.</summary>
    public void EndByUnreadableMap(DateTimeOffset now)
    {
        Require(SeriesState.Queued);
        Fail(SeriesFailureReason.ReadyMapUnreadable, now);
    }

    /// <summary>The run has started, but the model of the series cannot be loaded.</summary>
    public void EndByUnreadableModel(DateTimeOffset now)
    {
        Require(SeriesState.Running);
        Fail(SeriesFailureReason.ModelUnreadable, now);
    }

    /// <summary>The saved recordings can be deleted only while no run adds new ones.</summary>
    /// <exception cref="SeriesStateException">The series is running.</exception>
    public void CheckRecordingsCanBeDeleted()
    {
        if (State == SeriesState.Running)
        {
            throw new SeriesStateException(Id, State);
        }
    }

    /// <summary>Host or the database went down while the series ran.</summary>
    public void Interrupt()
    {
        Require(SeriesState.Running);
        State = SeriesState.Interrupted;
    }

    /// <summary>
    /// Stops a series that has no run. A running one is stopped by ending its run, see <see cref="EndRun"/>.
    /// </summary>
    /// <exception cref="SeriesStateException">The series is stopped or has ended.</exception>
    public void Stop()
    {
        if (State == SeriesState.Running)
        {
            throw new InvalidOperationException($"Series {Id} is running; only the end of its run can stop it.");
        }

        if (State is not (SeriesState.Queued or SeriesState.Interrupted))
        {
            throw new SeriesStateException(Id, State);
        }

        State = SeriesState.Stopped;
    }

    /// <summary>Puts the series back into the queue; its failed episodes will be run again.</summary>
    /// <param name="threads">Replaces the requested number when it is not null.</param>
    /// <param name="endOfQueue">The position behind all other series. An interrupted series keeps its own.</param>
    /// <exception cref="SeriesStateException">The series is neither stopped nor interrupted.</exception>
    /// <exception cref="InvalidEpisodeSetupException">The number of threads is outside its limits.</exception>
    public void Resume(int? threads, ProcessorCount processors, long endOfQueue)
    {
        if (State is not (SeriesState.Stopped or SeriesState.Interrupted))
        {
            throw new SeriesStateException(Id, State);
        }

        CheckThreads(threads, processors);
        if (State == SeriesState.Stopped)
        {
            QueuePosition = endOfQueue;
        }

        State = SeriesState.Queued;
        RequestedThreads = threads ?? RequestedThreads;
        UsedThreads = null;
        Failed = 0;
        LastErrorCode = null;
    }

    /// <summary>
    /// A training is deleted with whose models it was played, on one side or both. The series keeps the id and the last name.
    /// </summary>
    public void KeepModelName(long modelId, string name)
    {
        var (isOfHero, isOfEnemies) = (Settings.ModelId == modelId, Settings.Enemies.ModelId == modelId);
        if (!HasEnded || !(isOfHero || isOfEnemies))
        {
            throw new InvalidOperationException($"The model of series {Id} cannot be deleted.");
        }

        DeletedModelName = isOfHero ? name : DeletedModelName;
        DeletedEnemyModelName = isOfEnemies ? name : DeletedEnemyModelName;
    }

    private void Fail(SeriesFailureReason reason, DateTimeOffset now)
    {
        State = SeriesState.Failed;
        FailureReason = reason;
        Ended = now;
    }

    private void Require(SeriesState state)
    {
        if (State != state)
        {
            throw new InvalidOperationException($"Series {Id} is {State}, but must be {state}.");
        }
    }

    /// <summary>The settings of the generated maps and how their number of enemies is set. Both null with a ready map.</summary>
    private static (MapSettings? Map, EnemyAmount? Amount) GetMap(SeriesSettings settings)
    {
        if (settings.Map is { } map)
        {
            return EnemyRules.Calculate(map, settings.EnemyAmount);
        }

        EnemyRules.CheckIsOmitted(settings.EnemyAmount);
        return default;
    }

    private static void CheckThreads(int? threads, ProcessorCount processors)
    {
        if (threads is { } value)
        {
            EpisodeSetupValidator.CheckLimits(nameof(StartSeriesCommand.Threads), value, SeriesLimits.MinThreads, processors.Value);
        }
    }
}
