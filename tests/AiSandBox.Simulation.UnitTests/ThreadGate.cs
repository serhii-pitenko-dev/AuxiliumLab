namespace AiSandBox.Simulation.UnitTests;

/// <summary>Holds a thread of the program back at one place until the test opens it.</summary>
internal sealed class ThreadGate : IDisposable
{
    private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim open = new();

    /// <summary>Ends when the program has got to the gate.</summary>
    public Task Reached => reached.Task.WaitAsync(StateWatch.HangLimit);

    /// <summary>Called by the program. Later calls pass once the gate is open.</summary>
    public void Pass()
    {
        reached.TrySetResult();
        open.Wait(StateWatch.HangLimit);
    }

    public void Open() => open.Set();

    public void Dispose()
    {
        open.Set();
        open.Dispose();
    }
}
