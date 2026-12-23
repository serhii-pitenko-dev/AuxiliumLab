using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.LiveRuns;

/// <summary>Ends the live run when Host stops. Registered services stop after the server, so no request comes after it.</summary>
internal sealed class LiveRunShutdownService(ILiveRunShutdown shutdown) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <param name="cancellationToken">Cancelled when the shutdown takes too long.</param>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await shutdown.ExecuteAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host stops without waiting any longer, as it does for a BackgroundService.
        }
    }
}
