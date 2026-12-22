namespace AiSandBox.Simulation.Application;

/// <summary>
/// Wakes one waiter early. A signal given before the wait is kept. The waiter looks at the state again after every wait,
/// and whoever signals changes the state first; then no change is missed.
/// </summary>
internal sealed class WakeSignal(TimeProvider timeProvider)
{
    private volatile TaskCompletionSource source = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Set() => source.TrySetResult();

    /// <summary>Returns after a signal or when the time is over.</summary>
    public async Task WaitAsync(TimeSpan limit, CancellationToken cancellationToken = default)
    {
        // Timers count whole milliseconds; rounded down, the rest would be waited for in a busy loop.
        var wholeMilliseconds = TimeSpan.FromMilliseconds(Math.Ceiling(limit.TotalMilliseconds));

        // WaitAsync also ends its timer when the signal comes first.
        await source.Task.WaitAsync(wholeMilliseconds, timeProvider, cancellationToken)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        cancellationToken.ThrowIfCancellationRequested();
        if (source.Task.IsCompleted)
        {
            source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
