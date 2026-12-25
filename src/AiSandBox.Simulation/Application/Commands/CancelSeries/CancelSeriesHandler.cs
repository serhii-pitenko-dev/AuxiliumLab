using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.CancelSeries;

internal sealed class CancelSeriesHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    RecordingKeeper viewedRecordings,
    ILogger<CancelSeriesHandler> logger) : ICancelSeries
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                // Whatever state the run has reached, the series is deleted.
                await coordinator.CancelRunAsync(QueueItemKind.Series, id);
                try
                {
                    var series = await database.ChangeAsync(async (unitOfWork, token) =>
                    {
                        var found = await unitOfWork.FindAsync(id, token) ?? throw new SeriesNotFoundException(id);
                        unitOfWork.Remove(found);
                        return found;
                    });
                    logger.Cancelled(series);
                }
                finally
                {
                    // Also after an exception: it can be unknown whether the series was deleted.
                    viewedRecordings.Drop(id);
                }
            },
            cancellationToken);
}
