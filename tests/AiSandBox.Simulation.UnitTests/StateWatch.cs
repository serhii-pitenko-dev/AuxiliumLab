namespace AiSandBox.Simulation.UnitTests;

/// <summary>Waits for a state instead of a time. Whoever changes a watched state pulses afterwards.</summary>
internal sealed class StateWatch
{
    /// <summary>Only ends a test that would hang.</summary>
    public static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(30);

    private readonly Lock gate = new();
    private TaskCompletionSource changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Pulse()
    {
        lock (gate)
        {
            changed.SetResult();
            changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public async Task UntilAsync(Func<bool> condition, string description)
    {
        using var hang = new CancellationTokenSource(HangLimit);
        while (true)
        {
            Task next;
            lock (gate)
            {
                next = changed.Task;
            }

            if (condition())
            {
                return;
            }

            try
            {
                await next.WaitAsync(hang.Token);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail($"Waited in vain: {description}.");
            }
        }
    }
}
