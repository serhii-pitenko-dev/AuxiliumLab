using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.IntegrationTests;

/// <summary>A clock of Host that the test moves. Counts how often the worker began to wait.</summary>
internal sealed class RetryClock() : FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero))
{
    /// <summary>The time between two tries in the spec, written a second time on purpose.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// <summary>After this time without a command the worker looks at the queue by itself.</summary>
    public static readonly TimeSpan IdleInterval = TimeSpan.FromMinutes(1);

    private int pauses;
    private int idleWaits;

    /// <summary>Waits before the next try after a loss.</summary>
    public int Pauses => Volatile.Read(ref pauses);

    /// <summary>Waits with nothing to run.</summary>
    public int IdleWaits => Volatile.Read(ref idleWaits);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == RetryInterval)
        {
            Interlocked.Increment(ref pauses);
        }
        else if (dueTime == IdleInterval)
        {
            Interlocked.Increment(ref idleWaits);
        }

        return timer;
    }
}
