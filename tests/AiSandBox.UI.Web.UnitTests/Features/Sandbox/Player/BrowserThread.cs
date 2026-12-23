using System.Collections.Concurrent;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>
/// Everything runs on the thread of the test, as in the browser. Without it a wait that several others share goes on in the
/// thread pool.
/// </summary>
internal sealed class BrowserThread : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Work, object? State)> posted = [];

    public override void Post(SendOrPostCallback d, object? state) => posted.Enqueue((d, state));

    public void RunPosted()
    {
        while (posted.TryDequeue(out var item))
        {
            item.Work(item.State);
        }
    }
}
