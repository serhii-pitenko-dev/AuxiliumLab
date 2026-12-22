using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.DeleteRecordings;

internal sealed class DeleteRecordingsHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ILogger<DeleteRecordingsHandler> logger) : IDeleteRecordings
{
    public Task ExecuteAsync(long seriesId, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                var deleted = await database.ChangeAsync(async (unitOfWork, token) =>
                {
                    var series = await unitOfWork.FindAsync(seriesId, token) ?? throw new SeriesNotFoundException(seriesId);
                    series.CheckRecordingsCanBeDeleted();
                    return await unitOfWork.RemoveRecordingsAsync(seriesId, token);
                });
                logger.RecordingsDeleted(deleted, seriesId);
            },
            cancellationToken);
}
