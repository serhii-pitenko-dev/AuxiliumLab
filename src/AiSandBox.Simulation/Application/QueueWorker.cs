using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>The loop that recovers, chooses and runs. The one handling point for faults of the worker.</summary>
internal sealed class QueueWorker(
    QueueCoordinator coordinator,
    TimeProvider timeProvider,
    ILogger<QueueWorker> logger) : IQueueWorker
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
            IQueueRun? run = null;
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
                else if ((run = await coordinator.StartNextAsync(stoppingToken)) is not null)
                {
                    await WaitForEndAsync(run, stoppingToken);
                }
                else
                {
                    await coordinator.WaitForCommandAsync(IdleInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (DatabaseLostException lost)
            {
                // A failed recovery, choice or start is tried again after a pause: when a database can be read but not
                // written, the recovery succeeds and the next start fails again. After the loss of a run, or one
                // noticed by a command, the recovery comes at once.
                coordinator.NoticeLoss(lost.Reason);
                pause = run is null;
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

    private static async Task WaitForEndAsync(IQueueRun run, CancellationToken stoppingToken)
    {
        // Without the token: the run of a series saves its finished results first, then it ends by itself.
        await using var shutdown = stoppingToken.UnsafeRegister(static state => ((IQueueRun)state!).Shutdown(), run);
        await run.Completion;
    }
}
