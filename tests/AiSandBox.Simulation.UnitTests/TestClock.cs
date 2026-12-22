using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>A clock that the test moves. It knows its timers, so a test can wait until one is set before it moves on.</summary>
internal sealed class TestClock(StateWatch watch) : FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero))
{
    private readonly Lock gate = new();
    private readonly HashSet<Timer> timers = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Assert.AreEqual(Timeout.InfiniteTimeSpan, period, "Only single timers are expected.");
        var timer = new Timer(this, GetUtcNow() + dueTime);
        lock (gate)
        {
            timers.Add(timer);
        }

        timer.Inner = base.CreateTimer(
            _ =>
            {
                Remove(timer);
                callback(state);
            },
            null,
            dueTime,
            period);
        watch.Pulse();
        return timer;
    }

    /// <summary>Waits until a timer is set that fires after exactly this time.</summary>
    public Task UntilTimerAsync(TimeSpan dueTime) => watch.UntilAsync(
        () =>
        {
            lock (gate)
            {
                // Without the inner timer it would start only after the test has moved the clock.
                return timers.Any(timer => timer.Inner is not null && timer.DueAt == GetUtcNow() + dueTime);
            }
        },
        $"a timer of {dueTime}");

    /// <summary>Waits until every timer has fired or was disposed. Fails when one was left behind.</summary>
    public Task UntilNoTimerAsync() => watch.UntilAsync(
        () =>
        {
            lock (gate)
            {
                return timers.Count == 0;
            }
        },
        "no timer is left");

    private void Remove(Timer timer)
    {
        lock (gate)
        {
            timers.Remove(timer);
        }

        watch.Pulse();
    }

    private sealed class Timer(TestClock clock, DateTimeOffset dueAt) : ITimer
    {
        public ITimer? Inner { get; set; }

        public DateTimeOffset DueAt => dueAt;

        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();

        public void Dispose()
        {
            clock.Remove(this);
            Inner!.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
