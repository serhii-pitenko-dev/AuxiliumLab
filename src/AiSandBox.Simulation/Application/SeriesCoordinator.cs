using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// Lets the commands and the worker's choice of the next series take effect one after another, and knows whether the
/// database can be used. There is one lock for it. Its holder waits for the end of a run when it must end one, so a run
/// never takes the lock.
/// </summary>
internal sealed class SeriesCoordinator(
    SeriesDatabase database,
    IEpisodeRunner episodeRunner,
    ISeriesConfiguration configuration,
    ProcessorCount processors,
    TimeProvider timeProvider,
    ILogger<SeriesCoordinator> logger,
    ILogger<SeriesRun> runLogger) : IDisposable
{
    private readonly SemaphoreSlim commandLock = new(1, 1);
    private readonly WakeSignal workerSignal = new(timeProvider);

    // Used only by the holder of the lock.
    private SeriesRun? currentRun;
    private bool commandEndedRun;
    private bool runningWithoutRun;

    /// <summary>Protects the fields below. Held only for a moment.</summary>
    private readonly Lock readinessGate = new();

    private bool ready;
    private bool lossLogged;

    /// <summary>A command could not save, and nothing was saved since then.</summary>
    private bool savingFailed;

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
        commandEndedRun = false;
        runningWithoutRun = false;
        try
        {
            var result = await command();
            NoticeSaved();
            return result;
        }
        catch (DatabaseLostException lost)
        {
            if (!lost.NothingSaved && !commandEndedRun)
            {
                NoticeSavingFailed();
            }

            NoticeLoss(lost.Reason);
            currentRun?.LoseDatabase(lost.Reason);
            if (lost.NothingSaved && !commandEndedRun)
            {
                throw new DatabaseNotReadyException();
            }

            throw;
        }
        catch (Exception exception) when (runningWithoutRun && exception is not DatabaseNotReadyException)
        {
            // Only the recovery brings such a series out of its state. Not ready: the shutdown was faster than a stop,
            // which is no loss.
            NoticeLoss($"a series could not be deleted ({exception.GetType().Name})");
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
    /// Ends the current run and waits until it has ended. For commands only. Returns null when there is no run or
    /// it is the run of another series.
    /// </summary>
    /// <param name="seriesId">Null: whatever series runs.</param>
    /// <param name="request">Tells the run how to end.</param>
    public async Task<SeriesRunEnd?> EndRunAsync(long? seriesId, Action<SeriesRun> request)
    {
        if (currentRun is not { } run || (seriesId is not null && seriesId != run.SeriesId))
        {
            return null;
        }

        commandEndedRun = true;
        request(run);
        var end = await run.Completion;

        // The next command must see the saved state, not this end.
        currentRun = null;
        runningWithoutRun = end.State == SeriesState.Running;
        return end;
    }

    /// <summary>
    /// Starts the first series of the queue. Returns null when there is none, an interrupted series holds the queue, or
    /// the database is not ready. The run before must have ended.
    /// </summary>
    public async Task<SeriesRun?> StartNextAsync(CancellationToken stoppingToken)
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
            if (choice.Interrupted.Count > 0 || choice.Next is not null)
            {
                NoticeSaved();
            }

            EndLoss();
            foreach (var interrupted in choice.Interrupted)
            {
                logger.Interrupted(interrupted);
            }

            if (choice.Next is not { } next)
            {
                return null;
            }

            if (next.Threads != next.Series.UsedThreads)
            {
                logger.ThreadsAdjusted(next.Series.Id, next.Threads, processors.Value, next.Series.UsedThreads!.Value);
            }

            logger.Started(next.Series);
            currentRun = SeriesRun.Start(
                next.Series,
                next.SavedEpisodeNumbers,
                next.FailedEpisodesLimit,
                database,
                episodeRunner,
                timeProvider,
                runLogger);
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
    /// What the worker does before it runs anything, and again after every loss of the database: a series that is still
    /// running in the database has no run any more and becomes interrupted. Then commands are accepted. A loss has not
    /// ended yet: with nothing to interrupt, a database that cannot be written gets this far too.
    /// </summary>
    public async Task RecoverAsync(CancellationToken stoppingToken)
    {
        await commandLock.WaitAsync(stoppingToken);
        try
        {
            currentRun = null;
            var interrupted = await database.ChangeAsync(
                async (unitOfWork, token) =>
                {
                    var running = await unitOfWork.GetByStatesAsync([SeriesState.Running], token);
                    foreach (var series in running)
                    {
                        series.Interrupt();
                    }

                    return running;
                },
                stoppingToken);

            if (interrupted.Count > 0)
            {
                NoticeSaved();
            }

            BecomeReady();
            foreach (var series in interrupted)
            {
                logger.Interrupted(series);
            }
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

    private void NoticeSavingFailed()
    {
        lock (readinessGate)
        {
            savingFailed = true;
        }
    }

    private void NoticeSaved()
    {
        lock (readinessGate)
        {
            savingFailed = false;
        }
    }

    /// <summary>
    /// After the choice of a series has succeeded. When a command could not save, a choice that had nothing to save
    /// proves nothing: every further try of the user would be reported as a loss of its own.
    /// </summary>
    private void EndLoss()
    {
        lock (readinessGate)
        {
            if (!lossLogged || savingFailed)
            {
                return;
            }

            lossLogged = false;
        }

        logger.DatabaseBack();
    }

    private async Task<Choice> ChooseNextAsync(ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var holding = await unitOfWork.GetByStatesAsync(
            [SeriesState.Running, SeriesState.Interrupted], cancellationToken);

        // Nothing runs now. A start that was given up can be committed after the recovery has looked.
        var interrupted = holding.Where(series => series.State == SeriesState.Running).ToList();
        foreach (var series in interrupted)
        {
            series.Interrupt();
        }

        if (holding.Count > 0 || await unitOfWork.FindNextQueuedAsync(cancellationToken) is not { } next)
        {
            return new Choice(interrupted, null);
        }

        var savedEpisodeNumbers = next.Won + next.Lost > 0
            ? await unitOfWork.GetSavedEpisodeNumbersAsync(next.Id, cancellationToken)
            : [];
        var threads = next.RequestedThreads ?? configuration.GetThreads();
        var failedEpisodesLimit = configuration.GetFailedEpisodesLimit();
        next.Start(Math.Clamp(threads, SeriesLimits.MinThreads, processors.Value), timeProvider.GetUtcNow());
        return new Choice(interrupted, new NextSeries(next, threads, savedEpisodeNumbers, failedEpisodesLimit));
    }

    private sealed record Choice(IReadOnlyList<Series> Interrupted, NextSeries? Next);

    /// <param name="Threads">Before it was brought within the limits of this computer.</param>
    private sealed record NextSeries(
        Series Series,
        int Threads,
        IReadOnlyList<int> SavedEpisodeNumbers,
        int FailedEpisodesLimit);
}
