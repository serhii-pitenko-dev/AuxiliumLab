using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.IntegrationTests;

/// <summary>A clock of Host that the test moves. Counts how often the worker began to wait before its next try.</summary>
internal sealed class RetryClock() : FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero))
{
    /// <summary>The time between two tries in the spec, written a second time on purpose.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private int pauses;

    public int Pauses => Volatile.Read(ref pauses);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == RetryInterval)
        {
            Interlocked.Increment(ref pauses);
        }

        return timer;
    }
}
