using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>A clock that the test moves. Tells when the client has started to wait anew.</summary>
internal sealed class WatchedClock : FakeTimeProvider
{
    private readonly Channel<TimeSpan> changes = Channel.CreateUnbounded<TimeSpan>();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        new WatchedTimer(base.CreateTimer(callback, state, dueTime, period), changes.Writer);

    /// <summary>Waits until a timer was set to another time.</summary>
    public async Task WaitForChangeAsync(CancellationToken cancellationToken) =>
        await changes.Reader.ReadAsync(cancellationToken);

    private sealed class WatchedTimer(ITimer timer, ChannelWriter<TimeSpan> changes) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            var isChanged = timer.Change(dueTime, period);
            changes.TryWrite(dueTime);
            return isChanged;
        }

        public void Dispose() => timer.Dispose();

        public ValueTask DisposeAsync() => timer.DisposeAsync();
    }
}
