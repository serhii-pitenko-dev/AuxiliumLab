using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.ResumeSeries;

internal sealed class ResumeSeriesHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ProcessorCount processors,
    ILogger<ResumeSeriesHandler> logger) : IResumeSeries
{
    public Task ExecuteAsync(long id, int? threads, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                var series = await database.ChangeAsync(async (unitOfWork, token) =>
                {
                    var found = await unitOfWork.FindAsync(id, token) ?? throw new SeriesNotFoundException(id);
                    found.Resume(threads, processors, await unitOfWork.GetEndOfQueueAsync(token));
                    return found;
                });
                logger.Resumed(series);
                return series.Id;
            },
            cancellationToken);
}
