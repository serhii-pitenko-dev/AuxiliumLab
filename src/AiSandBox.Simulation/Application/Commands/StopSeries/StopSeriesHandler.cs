using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StopSeries;

internal sealed class StopSeriesHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    ILogger<StopSeriesHandler> logger) : IStopSeries
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(() => StopAsync(id), cancellationToken);

    private async Task StopAsync(long id)
    {
        if (await coordinator.EndSeriesRunAsync(id, run => run.Stop(others: false)) is { } end)
        {
            switch (end.State)
            {
                case SeriesState.Stopped:
                    return;
                case SeriesState.Running:
                    // The shutdown was faster: the next start of the worker makes it interrupted.
                    throw new DatabaseNotReadyException();
                default:
                    throw new SeriesStateException(id, end.State);
            }
        }

        var series = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            var found = await unitOfWork.FindAsync(id, token) ?? throw new SeriesNotFoundException(id);
            found.StopWithoutRun();
            return found;
        });
        logger.Stopped(series);
    }
}
