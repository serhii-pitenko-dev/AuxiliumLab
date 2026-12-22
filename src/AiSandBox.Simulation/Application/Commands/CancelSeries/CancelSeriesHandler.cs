using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.CancelSeries;

internal sealed class CancelSeriesHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ILogger<CancelSeriesHandler> logger) : ICancelSeries
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                // Whatever state the run has reached, the series is deleted.
                await coordinator.EndRunAsync(id, run => run.Cancel());
                var series = await database.ChangeAsync(async (unitOfWork, token) =>
                {
                    var found = await unitOfWork.FindAsync(id, token) ?? throw new SeriesNotFoundException(id);
                    unitOfWork.Remove(found);
                    return found;
                });
                logger.Cancelled(series);
                return series.Id;
            },
            cancellationToken);
}
