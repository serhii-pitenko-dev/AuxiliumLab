using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// Reads the same thing again and again: read, wait 5 seconds after the end of the read, read. Two reads never overlap.
/// Components create it with <see cref="PollingComponent.Poll"/>.
/// </summary>
internal sealed class Poller : IDisposable
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly Func<CancellationToken, Task<Action>> read;
    private readonly Action<ApiException> fail;
    private readonly bool untilSuccess;
    private readonly TimeProvider time;
    private readonly Func<bool>? isFinal;
    private readonly Lock gate = new();

    /// <summary>One read and the wait after it. Cancelled to begin the next one now.</summary>
    private CancellationTokenSource round = new();

    private bool isClosed;

    /// <summary>The code of the failure that was reported since the last success.</summary>
    private string? reported;

    /// <param name="read">Reads and returns the action that shows the answer. It is not called for a dropped answer.</param>
    /// <param name="fail">
    /// Gets a failure once, not at every read. Never gets <see cref="ApiException.IsUnavailable"/>: the bar shows that.
    /// </param>
    /// <param name="untilSuccess">Repeat only failed reads; after a success read again only on <see cref="ReadNow"/>.</param>
    /// <param name="time">The clock.</param>
    /// <param name="isFinal">
    /// Asked after a success: true when what is shown cannot change any more. Then it goes on as with
    /// <paramref name="untilSuccess"/>.
    /// </param>
    public Poller(
        Func<CancellationToken, Task<Action>> read,
        Action<ApiException> fail,
        bool untilSuccess,
        TimeProvider time,
        Func<bool>? isFinal = null)
    {
        this.read = read;
        this.fail = fail;
        this.untilSuccess = untilSuccess;
        this.time = time;
        this.isFinal = isFinal;
    }

    /// <summary>Runs until <see cref="Dispose"/>.</summary>
    public async Task RunAsync()
    {
        while (GetRound() is { } token)
        {
            var succeeded = await ReadAsync(token);
            var isDone = succeeded && (untilSuccess || isFinal?.Invoke() == true);
            var wait = isDone ? Timeout.InfiniteTimeSpan : Interval;
            await Task.Delay(wait, time, token)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    /// <summary>
    /// Reads at once, for example after a command. A read that is running is ended and its answer dropped, because it can be
    /// older than the command.
    /// </summary>
    public void ReadNow()
    {
        CancellationTokenSource current;
        lock (gate)
        {
            current = round;
        }

        current.Cancel();
    }

    /// <summary>Ends the reads without a message.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            isClosed = true;
        }

        ReadNow();
    }

    private CancellationToken? GetRound()
    {
        lock (gate)
        {
            if (isClosed)
            {
                return null;
            }

            if (round.IsCancellationRequested)
            {
                round = new CancellationTokenSource();
            }

            return round.Token;
        }
    }

    private async Task<bool> ReadAsync(CancellationToken token)
    {
        Action show;
        try
        {
            show = await read(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return false;
        }
        catch (ApiException exception)
        {
            if (!token.IsCancellationRequested && !exception.IsUnavailable && reported != exception.Code)
            {
                reported = exception.Code;
                fail(exception);
            }

            return false;
        }

        if (token.IsCancellationRequested)
        {
            return false;
        }

        reported = null;
        show();
        return true;
    }
}
