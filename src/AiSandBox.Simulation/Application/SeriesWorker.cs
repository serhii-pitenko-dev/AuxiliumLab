using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>The loop that recovers, chooses and runs. The one handling point for faults of the worker.</summary>
internal sealed class SeriesWorker(
    SeriesCoordinator coordinator,
    TimeProvider timeProvider,
    ILogger<SeriesWorker> logger) : ISeriesWorker
{
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Every command wakes the worker. It also looks by itself, because a start that was reported as lost can still be
    /// committed late, and nobody signals that.
    /// </summary>
    internal static readonly TimeSpan IdleInterval = TimeSpan.FromMinutes(1);

    public async Task RunAsync(CancellationToken stoppingToken)
    {
        var pause = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            var recovering = !coordinator.IsReady;
            try
            {
                if (pause)
                {
                    pause = false;
                    await Task.Delay(RetryInterval, timeProvider, stoppingToken);
                }

                if (recovering)
                {
                    await coordinator.RecoverAsync(stoppingToken);
                }
                else
                {
                    await RunNextAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (DatabaseLostException lost)
            {
                // The first recovery comes at once, the next ones with pauses.
                coordinator.NoticeLoss(lost.Reason);
                pause = recovering;
            }
            catch (Exception exception)
            {
                logger.WorkerFailed(exception);
                coordinator.RejectCommands();
                pause = true;
            }
        }

        // Nobody would run what they start, and the shutdown has already ended the run.
        coordinator.RejectCommands();
    }

    private async Task RunNextAsync(CancellationToken stoppingToken)
    {
        if (await coordinator.StartNextAsync(stoppingToken) is not { } run)
        {
            await coordinator.WaitForCommandAsync(IdleInterval, stoppingToken);
            return;
        }

        // Without the token: the run saves its finished results first, then it ends by itself.
        await using var shutdown = stoppingToken.UnsafeRegister(static state => ((SeriesRun)state!).Shutdown(), run);
        await run.Completion;
    }
}
