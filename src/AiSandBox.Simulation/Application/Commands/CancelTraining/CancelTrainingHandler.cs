using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.CancelTraining;

internal sealed class CancelTrainingHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    LiveRunKeeper liveRuns,
    ILogger<CancelTrainingHandler> logger) : ICancelTraining
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        coordinator.ExecuteAsync(
            async () =>
            {
                // Nobody can use the model of a running one yet. When it has just ended by itself, this changes nothing.
                await coordinator.CancelRunAsync(QueueItemKind.Training, id);
                var training = await database.ChangeAsync((unitOfWork, token) => RemoveAsync(id, unitOfWork, token));
                liveRuns.NoticeDeletedModel(id);
                logger.Cancelled(training);
            },
            cancellationToken);

    private static async Task<Training> RemoveAsync(
        long id, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        // Series and trainings are started under the lock of the coordinator, but presets are saved without it. The lock of the
        // training is for a start of them that was given up and can still be committed.
        var presets = await unitOfWork.LockPresetsAsync(cancellationToken);
        var training = await unitOfWork.FindTrainingToDeleteAsync(id, cancellationToken)
            ?? throw new TrainingNotFoundException(id);
        var series = await unitOfWork.GetByModelAsync(id, cancellationToken);
        var trainings = await unitOfWork.GetTrainingsByModelAsync(id, cancellationToken);
        var openSeries = series.Where(item => !item.HasEnded).Select(item => item.Id).ToList();
        var presetNames = presets.GetNamesWithModel(id);
        var openTrainings = trainings.Where(item => !item.HasEnded).Select(item => item.Name).ToList();
        if (openSeries.Count > 0 || presetNames.Count > 0 || openTrainings.Count > 0)
        {
            throw new ModelInUseException(id, openSeries, presetNames, openTrainings);
        }

        foreach (var ended in series)
        {
            ended.KeepModelName(id, training.Name);
        }

        foreach (var ended in trainings)
        {
            ended.KeepOpponentName(training.Name);
        }

        unitOfWork.Remove(training);
        return training;
    }
}
