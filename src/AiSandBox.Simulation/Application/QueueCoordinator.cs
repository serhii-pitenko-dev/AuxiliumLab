using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// Lets the commands and the worker's choice of the next series or training take effect one after another, and knows whether
/// the database can be used. There is one lock for it, for both kinds. Its holder waits for the end of a run when it must end one, so a run
/// never takes the lock.
/// </summary>
internal sealed class QueueCoordinator(
    SeriesDatabase database,
    IEpisodeRunner episodeRunner,
    ISeriesConfiguration configuration,
    ProcessorCount processors,
    RecordingBuffer recordingBuffer,
    TrainingRunFactory trainingRuns,
    ITrainedModelLoader modelLoader,
    TimeProvider timeProvider,
    ILogger<QueueCoordinator> logger,
    ILogger<SeriesRun> runLogger) : IDisposable
{
    private readonly SemaphoreSlim commandLock = new(1, 1);
    private readonly WakeSignal workerSignal = new(timeProvider);

    // Used only by the holder of the lock.
    private IQueueRun? currentRun;

    /// <summary>The command has ended a run or saved something, so a loss afterwards never means that nothing was changed.</summary>
    private bool commandHasChanged;
    private bool runningWithoutRun;

    /// <summary>Protects the fields below. Held only for a moment.</summary>
    private readonly Lock readinessGate = new();

    private bool ready;
    private bool lossLogged;

    /// <summary>Cancelled when the database stops being ready.</summary>
    private CancellationTokenSource notReady = new();

    public bool IsReady
    {
        get
        {
            lock (readinessGate)
            {
                return ready;
            }
        }
    }

    /// <summary>Runs a command alone. After it has the lock it runs to its end.</summary>
    /// <param name="requestAborted">Ends the waiting for the lock.</param>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used; the command changed nothing.</exception>
    /// <exception cref="DatabaseLostException">Lost during the command; whether it has happened is unknown.</exception>
    public async Task<T> ExecuteAsync<T>(Func<Task<T>> command, CancellationToken requestAborted)
    {
        await EnterForCommandAsync(requestAborted);
        commandHasChanged = false;
        runningWithoutRun = false;
        try
        {
            return await command();
        }
        catch (DatabaseLostException lost)
        {
            NoticeLoss(lost.Reason);
            currentRun?.LoseDatabase(lost.Reason);
            if (lost.NothingSaved && !commandHasChanged)
            {
                throw new DatabaseNotReadyException();
            }

            throw;
        }
        catch (Exception exception) when (runningWithoutRun && exception is not DatabaseNotReadyException)
        {
            // Only the recovery brings such a series or training out of its state. Not ready: the shutdown was faster than
            // a stop, which is no loss.
            NoticeLoss($"a series or training could not be deleted ({exception.GetType().Name})");
            throw;
        }
        finally
        {
            commandLock.Release();
            workerSignal.Set();
        }
    }

    /// <inheritdoc cref="ExecuteAsync{T}"/>
    public Task ExecuteAsync(Func<Task> command, CancellationToken requestAborted) => ExecuteAsync(
        async () =>
        {
            await command();
            return true;
        },
        requestAborted);

    /// <summary>
    /// Ends the run of a series and waits until it has ended. For commands only. Returns null when no series runs or it is
    /// another one.
    /// </summary>
    /// <param name="seriesId">Null: whatever series runs.</param>
    /// <param name="request">Tells the run how to end.</param>
    public async Task<SeriesRunEnd?> EndSeriesRunAsync(long? seriesId, Action<SeriesRun> request)
    {
        if (currentRun is not SeriesRun run || (seriesId is not null && seriesId != run.SeriesId))
        {
            return null;
        }

        return (SeriesRunEnd)await EndRunAsync(run, () => request(run));
    }

    /// <summary>
    /// Ends the run of a series or training that will be deleted, and waits until it has ended. For commands only. Does nothing
    /// when it does not run.
    /// </summary>
    public async Task CancelRunAsync(QueueItemKind kind, long id)
    {
        if (currentRun is { } run && (run.Kind, run.Id) == (kind, id))
        {
            await EndRunAsync(run, run.Cancel);
        }
    }

    /// <summary>
    /// A command with more than one transaction has saved the first one. From now on a loss of the database is reported as unknown,
    /// also when nothing of the next one was saved. For commands only.
    /// </summary>
    public void NoticeChange() => commandHasChanged = true;

    /// <summary>
    /// Changes a training that goes on when it runs: not at the same time as a save of its run. For commands only.
    /// </summary>
    public Task<T> ChangeTrainingAsync<T>(long id, Func<Task<T>> change) =>
        currentRun is TrainingRun run && run.Id == id ? run.BetweenSavesAsync(change) : change();

    /// <summary>
    /// Starts the first series or training of the queue. Returns null when there is none, an interrupted series holds the
    /// queue, or the database is not ready. Also null when the first one cannot run because of its ready map: it has failed,
    /// and <see cref="WaitForCommandAsync"/> returns at once. The run before must have ended.
    /// </summary>
    public async Task<IQueueRun?> StartNextAsync(CancellationToken stoppingToken)
    {
        await commandLock.WaitAsync(stoppingToken);
        try
        {
            currentRun = null;
            if (!IsReady)
            {
                return null;
            }

            var choice = await database.ChangeAsync(ChooseNextAsync, stoppingToken);
            EndLoss();
            LogWithoutRun(choice.WithoutRun);
            if (choice.Unreadable is { } unreadable)
            {
                logger.RunEnded(unreadable.Series, unreadable.Problem);

                // The worker chooses again without a pause; a command that waits can come before it.
                workerSignal.Set();
            }

            if (choice.NextTraining is { } training)
            {
                logger.Started(training);
                currentRun = trainingRuns.Start(training, choice.OpponentModel);
                return currentRun;
            }

            if (choice.NextSeries is not { } next)
            {
                return null;
            }

            if (next.ConfiguredThreads is { } configuredThreads)
            {
                logger.WrongSetting(configuredThreads);
            }

            logger.WrongSetting(next.FailedEpisodesLimit);
            if (next.Threads != next.Series.UsedThreads)
            {
                logger.ThreadsAdjusted(next.Series.Id, next.Threads, processors.Value, next.Series.UsedThreads!.Value);
            }

            logger.Started(next.Series);
            currentRun = SeriesRun.Start(
                next.Series,
                next.ReadyMap,
                next.SavedEpisodeNumbers,
                next.SavedRecordings,
                next.FailedEpisodesLimit.Used,
                recordingBuffer,
                database,
                episodeRunner,
                timeProvider,
                runLogger,
                next.Series.Settings.ModelId is null
                    ? null
                    : () => modelLoader.LoadSaved(next.Model, next.Series.Settings.VisionRadius),
                next.Series.Settings.Enemies.ModelId is null
                    ? null
                    : () => modelLoader.LoadSaved(next.EnemyModel, next.Series.Settings.Enemies.VisionRadius));
            return currentRun;
        }
        catch (DatabaseLostException lost)
        {
            NoticeLoss(lost.Reason);
            throw;
        }
        finally
        {
            commandLock.Release();
        }
    }

    /// <summary>
    /// What the worker does before it runs anything, and again after every loss of the database: what is still running in the
    /// database has no run any more. A series becomes interrupted, a training failed. Then commands are accepted. A loss has not
    /// ended yet: with nothing to change, a database that cannot be written gets this far too.
    /// </summary>
    public async Task RecoverAsync(CancellationToken stoppingToken)
    {
        await commandLock.WaitAsync(stoppingToken);
        try
        {
            currentRun = null;
            var withoutRun = await database.ChangeAsync(
                async (unitOfWork, token) => EndWithoutRun(await unitOfWork.GetRunningAsync(token)), stoppingToken);

            BecomeReady();
            LogWithoutRun(withoutRun);
        }
        finally
        {
            commandLock.Release();
        }
    }

    /// <summary>Rejects commands until the next recovery. One message per loss, however many notice it.</summary>
    public void NoticeLoss(string reason)
    {
        bool isNew;
        lock (readinessGate)
        {
            isNew = !lossLogged;
            lossLogged = true;
        }

        if (isNew)
        {
            logger.DatabaseLost(reason);
        }

        RejectCommands();
    }

    /// <summary>Rejects commands until the next recovery, also those that wait for the lock.</summary>
    public void RejectCommands()
    {
        CancellationTokenSource waiting;
        lock (readinessGate)
        {
            ready = false;
            waiting = notReady;
        }

        waiting.Cancel();
    }

    /// <summary>Waits until a command has ended or the time is over.</summary>
    public Task WaitForCommandAsync(TimeSpan limit, CancellationToken stoppingToken) =>
        workerSignal.WaitAsync(limit, stoppingToken);

    public void Dispose()
    {
        commandLock.Dispose();
        notReady.Dispose();
    }

    private async Task EnterForCommandAsync(CancellationToken requestAborted)
    {
        CancellationToken lost;
        lock (readinessGate)
        {
            if (!ready)
            {
                throw new DatabaseNotReadyException();
            }

            lost = notReady.Token;
        }

        using var either = CancellationTokenSource.CreateLinkedTokenSource(requestAborted, lost);
        try
        {
            await commandLock.WaitAsync(either.Token);
        }
        catch (OperationCanceledException) when (!requestAborted.IsCancellationRequested)
        {
            throw new DatabaseNotReadyException();
        }

        if (!IsReady)
        {
            commandLock.Release();
            throw new DatabaseNotReadyException();
        }
    }

    private void BecomeReady()
    {
        lock (readinessGate)
        {
            notReady = new CancellationTokenSource();
            ready = true;
        }
    }

    /// <summary>Changes all that are saved as running but have no run, and returns them.</summary>
    private QueueContent EndWithoutRun(QueueContent content)
    {
        var withoutRun = new QueueContent(
            [.. content.Series.Where(series => series.State == SeriesState.Running)],
            [.. content.Trainings.Where(training => training.State == TrainingState.Running)]);
        foreach (var series in withoutRun.Series)
        {
            series.Interrupt();
        }

        foreach (var training in withoutRun.Trainings)
        {
            training.Fail(TrainingFailureReason.Interrupted, timeProvider.GetUtcNow());
        }

        return withoutRun;
    }

    private void LogWithoutRun(QueueContent withoutRun)
    {
        foreach (var series in withoutRun.Series)
        {
            logger.Interrupted(series);
        }

        foreach (var training in withoutRun.Trainings)
        {
            logger.Failed(training);
        }
    }

    /// <summary>For commands only.</summary>
    private async Task<QueueRunEnd> EndRunAsync(IQueueRun run, Action request)
    {
        commandHasChanged = true;
        request();
        var end = await run.Completion;

        // The next command must see the saved state, not this end.
        currentRun = null;
        runningWithoutRun = end.IsStillRunning;
        return end;
    }

    /// <summary>After the choice has succeeded, also when there was nothing to start.</summary>
    private void EndLoss()
    {
        lock (readinessGate)
        {
            if (!lossLogged)
            {
                return;
            }

            lossLogged = false;
        }

        logger.DatabaseBack();
    }

    private async Task<Choice> ChooseNextAsync(ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        // One moment: a start that was given up can be committed between two reads. Then the first would not see the series
        // as running and the second not as queued, and the next one would overtake it.
        var open = await unitOfWork.GetOpenAsync(cancellationToken);

        // Nothing runs now. A start that was given up can be committed after the recovery has looked.
        var withoutRun = EndWithoutRun(open);
        var next = open.Series.Count == 0 ? null : open.Series[0];
        var nextTraining = open.Trainings.FirstOrDefault(training => training.State == TrainingState.Queued);

        // A training never holds the queue after its end, also not after an interruption.
        if (open.Series.Any(series => series.State == SeriesState.Interrupted))
        {
            return new Choice(withoutRun);
        }

        // Only the chosen one is changed, so nothing is saved for the others. The same order as in QueueOrder.
        if (nextTraining is not null && (next is null || nextTraining.QueuePosition < next.QueuePosition))
        {
            nextTraining.Start(timeProvider.GetUtcNow());
            var chosen = nextTraining.Settings;
            var opponentModel = await FindModelAsync(chosen.ModelId, ActorSide.Hero)
                ?? await FindModelAsync(chosen.Enemies.ModelId, ActorSide.Enemy);
            return new Choice(withoutRun, NextTraining: nextTraining, OpponentModel: opponentModel);
        }

        if (next is null)
        {
            return new Choice(withoutRun);
        }

        WorldState? readyMap;
        try
        {
            readyMap = next.ReadyMap is null ? null : await ReadReadyMapAsync(unitOfWork, next.Id, cancellationToken);
        }
        catch (RecordingUnreadableException problem)
        {
            // An end of this series, not of the choice: the queue goes on.
            next.EndByUnreadableMap(timeProvider.GetUtcNow());
            return new Choice(withoutRun, Unreadable: new UnreadableSeries(next, problem));
        }

        var model = await FindModelAsync(next.Settings.ModelId, ActorSide.Hero);
        var enemyModel = await FindModelAsync(next.Settings.Enemies.ModelId, ActorSide.Enemy);
        var savedEpisodeNumbers = next.Won + next.Lost > 0
            ? await unitOfWork.GetSavedEpisodeNumbersAsync(next.Id, cancellationToken)
            : [];
        var savedRecordings = next.Recording is null
            ? 0
            : await unitOfWork.CountRecordingsAsync(next.Id, cancellationToken);
        var configuredThreads = next.RequestedThreads is null ? configuration.GetThreads() : null;
        var threads = next.RequestedThreads ?? configuredThreads!.Used;
        var failedEpisodesLimit = configuration.GetFailedEpisodesLimit();
        next.Start(Math.Clamp(threads, SeriesLimits.MinThreads, processors.Value), timeProvider.GetUtcNow());
        return new Choice(
            withoutRun,
            new NextSeries(
                next,
                readyMap,
                model,
                enemyModel,
                threads,
                configuredThreads,
                savedEpisodeNumbers,
                savedRecordings,
                failedEpisodesLimit));

        async Task<SavedModel?> FindModelAsync(long? id, ActorSide side) =>
            id is { } given ? await unitOfWork.FindModelAsync(given, side, cancellationToken) : null;
    }

    /// <exception cref="RecordingUnreadableException">The map is damaged or missing.</exception>
    private static async Task<WorldState> ReadReadyMapAsync(
        ISeriesUnitOfWork unitOfWork,
        long seriesId,
        CancellationToken cancellationToken)
    {
        var saved = await unitOfWork.FindReadyMapAsync(seriesId, cancellationToken)
            ?? throw new RecordingUnreadableException("the ready map is missing");
        return RecordingFormat.ReadReadyMap(saved.FormatVersion, saved.Body);
    }

    /// <summary>At most one of series, training and unreadable series.</summary>
    /// <param name="WithoutRun">See <see cref="EndWithoutRun"/>.</param>
    /// <param name="OpponentModel">Of the training. Null when it needs none, and when the one it needs is missing.</param>
    private sealed record Choice(
        QueueContent WithoutRun,
        NextSeries? NextSeries = null,
        Training? NextTraining = null,
        SavedModel? OpponentModel = null,
        UnreadableSeries? Unreadable = null);

    /// <summary>It was the turn of this series, but its ready map cannot be read.</summary>
    private sealed record UnreadableSeries(Series Series, RecordingUnreadableException Problem);

    /// <param name="ReadyMap">Null when every episode generates its own map.</param>
    /// <param name="Model">Of the hero. Null when it needs none, and when the one it needs is missing.</param>
    /// <param name="EnemyModel">As the one of the hero.</param>
    /// <param name="Threads">Before it was brought within the limits of this computer.</param>
    /// <param name="ConfiguredThreads">Null when the series has its own number.</param>
    private sealed record NextSeries(
        Series Series,
        WorldState? ReadyMap,
        SavedModel? Model,
        SavedModel? EnemyModel,
        int Threads,
        SeriesSetting? ConfiguredThreads,
        IReadOnlyList<int> SavedEpisodeNumbers,
        int SavedRecordings,
        SeriesSetting FailedEpisodesLimit);
}
