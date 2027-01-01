using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.DeleteRecording;

internal sealed class DeleteRecordingHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    RecordingKeeper viewedRecordings,
    ILogger<DeleteRecordingHandler> logger) : IDeleteRecording
{
    public Task ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                try
                {
                    await database.ChangeAsync(async (unitOfWork, token) =>
                    {
                        var series = await unitOfWork.FindAsync(seriesId, token)
                            ?? throw new SeriesNotFoundException(seriesId);
                        series.CheckRecordingsCanBeDeleted();
                        return await unitOfWork.RemoveRecordingAsync(seriesId, episode, token)
                            ? true
                            : throw new RecordingNotFoundException(seriesId, episode);
                    });
                    logger.RecordingDeleted(episode, seriesId);
                }
                finally
                {
                    // Also after an exception: it can be unknown whether it was deleted.
                    viewedRecordings.Drop(seriesId);
                }
            },
            cancellationToken);
}
