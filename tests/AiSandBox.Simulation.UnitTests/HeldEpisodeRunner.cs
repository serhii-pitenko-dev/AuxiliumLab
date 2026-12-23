using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Holds every episode back before its map is made, after its last step, or not at all. It ignores the token, like the
/// engine while it makes a map.
/// </summary>
internal sealed class HeldEpisodeRunner(IEpisodeRunner real, bool atMap = false, bool atEnd = false) : IEpisodeRunner
{
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends when an episode is held back.</summary>
    public Task Reached => reached.Task.WaitAsync(StateWatch.HangLimit);

    public void Release() => released.SetResult();

    public async Task<EpisodeResult> RunAsync(
        EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken)
    {
        await HoldAsync(atMap);
        var result = await real.RunAsync(setup, listener, cancellationToken);
        await HoldAsync(atEnd);
        return result;
    }

    private Task HoldAsync(bool holds)
    {
        if (!holds)
        {
            return Task.CompletedTask;
        }

        reached.TrySetResult();
        return released.Task;
    }
}
