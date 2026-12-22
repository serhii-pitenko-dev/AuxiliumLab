using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StopAllSeries;

internal sealed class StopAllSeriesHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ILogger<StopAllSeriesHandler> logger) : IStopAllSeries
{
    public Task ExecuteAsync(CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(StopAsync, cancellationToken);

    /// <summary>Returns the number of series that it stopped besides the one that ran.</summary>
    private async Task<int> StopAsync()
    {
        var end = await coordinator.EndRunAsync(seriesId: null, run => run.Stop(others: true));
        if (end is { State: SeriesState.Running })
        {
            // The shutdown was faster: the next start of the worker makes the series interrupted.
            throw new DatabaseNotReadyException();
        }

        if (end is { OthersStopped: true })
        {
            return 0;
        }

        // Nothing ran, or the run ended by itself before it got the request.
        var stopped = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            var open = await unitOfWork.GetByStatesAsync(
                [SeriesState.Queued, SeriesState.Interrupted, SeriesState.Running], token);
            foreach (var series in open)
            {
                series.StopWithoutRun();
            }

            return open;
        });
        foreach (var series in stopped)
        {
            logger.Stopped(series);
        }

        return stopped.Count;
    }
}
