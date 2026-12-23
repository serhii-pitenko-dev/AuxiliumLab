using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// All access to the saved series and presets. Gives up when the database does not answer in time, because the driver itself can
/// react much later than its own time limit.
/// </summary>
internal sealed class SeriesDatabase(ISeriesUnitOfWorkFactory unitsOfWork, TimeProvider timeProvider)
{
    internal static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(30);

    /// <summary>One transaction: runs <paramref name="change"/> and saves what it changed.</summary>
    /// <param name="change">
    /// Loads and changes, does not save. When it is given up it goes on in the background, so it must not write to
    /// anything outside of it.
    /// </param>
    /// <param name="cancellationToken">Stops the waiting. It is then unknown whether the change was saved.</param>
    /// <exception cref="DatabaseLostException">The database failed or did not answer in time.</exception>
    public async Task<T> ChangeAsync<T>(
        Func<ISeriesUnitOfWork, CancellationToken, Task<T>> change,
        CancellationToken cancellationToken = default)
    {
        var saveStarted = 0;
        try
        {
            return await WaitForAnswerAsync(
                async token =>
                {
                    await using var unitOfWork = unitsOfWork.Create();
                    var result = await change(unitOfWork, token);

                    // In this order: whoever cancels the token and then sees no started save can rely on it.
                    Interlocked.Exchange(ref saveStarted, 1);
                    token.ThrowIfCancellationRequested();
                    await unitOfWork.SaveAsync(token);
                    return result;
                },
                cancellationToken);
        }
        catch (DatabaseLostException lost) when (Volatile.Read(ref saveStarted) == 0)
        {
            throw new DatabaseLostException(lost.Reason) { NothingSaved = true };
        }
    }

    /// <summary>
    /// <see cref="ChangeAsync"/> for a command that needs the database but not the worker. The coordinator tells the two
    /// kinds of loss apart for the other commands.
    /// </summary>
    /// <exception cref="DatabaseNotReadyException">Lost before the save; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost during the save; whether it was done is unknown.</exception>
    public async Task<T> ChangeWithoutCoordinatorAsync<T>(
        Func<ISeriesUnitOfWork, CancellationToken, Task<T>> change,
        CancellationToken cancellationToken)
    {
        try
        {
            return await ChangeAsync(change, cancellationToken);
        }
        catch (DatabaseLostException lost) when (lost.NothingSaved)
        {
            throw new DatabaseNotReadyException();
        }
    }

    /// <exception cref="DatabaseNotReadyException">The database failed or did not answer in time.</exception>
    public async Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await WaitForAnswerAsync(read, cancellationToken);
        }
        catch (DatabaseLostException)
        {
            throw new DatabaseNotReadyException();
        }
    }

    private async Task<T> WaitForAnswerAsync<T>(
        Func<CancellationToken, Task<T>> access,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cancellation = new CancellationTokenSource();

        // A task of its own, because the driver can also block before its first await.
        var answer = Task.Run(() => access(cancellation.Token), CancellationToken.None);
        await ((Task)answer).WaitAsync(AnswerLimit, timeProvider, cancellationToken)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (answer.IsCompleted)
        {
            cancellation.Dispose();
            return await answer;
        }

        // Not awaited: with a server that does not answer it can take minutes.
        _ = AbandonAsync(answer, cancellation);
        cancellationToken.ThrowIfCancellationRequested();
        throw new DatabaseLostException($"no answer within {AnswerLimit.TotalSeconds} seconds");
    }

    /// <summary>Observes the exception of the task. The task disposes its own unit of work when it ends.</summary>
    private static async Task AbandonAsync(Task answer, CancellationTokenSource cancellation)
    {
        await cancellation.CancelAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await answer.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        cancellation.Dispose();
    }
}
