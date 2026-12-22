using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StopSeries;

internal sealed class StopSeriesHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ILogger<StopSeriesHandler> logger) : IStopSeries
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(() => StopAsync(id), cancellationToken);

    private async Task<SeriesState> StopAsync(long id)
    {
        if (await coordinator.EndRunAsync(id, run => run.Stop(others: false)) is { } end)
        {
            return end.State switch
            {
                SeriesState.Stopped => end.State,

                // The shutdown was faster: the next start of the worker makes it interrupted.
                SeriesState.Running => throw new DatabaseNotReadyException(),
                _ => throw new SeriesStateException(id, end.State),
            };
        }

        var series = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            var found = await unitOfWork.FindAsync(id, token) ?? throw new SeriesNotFoundException(id);
            found.StopWithoutRun();
            return found;
        });
        logger.Stopped(series);
        return series.State;
    }
}
