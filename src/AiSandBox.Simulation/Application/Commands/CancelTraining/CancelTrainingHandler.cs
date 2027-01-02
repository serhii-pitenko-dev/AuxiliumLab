using AiSandBox.Simulation.Application.Experiments;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Trainings;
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
                var (training, experiment) = await database.ChangeAsync(
                    (unitOfWork, token) => RemoveAsync(id, unitOfWork, token));
                liveRuns.NoticeDeletedModel(id);
                logger.Cancelled(training);
                if (experiment is not null)
                {
                    logger.Deleted(experiment);
                }
            },
            cancellationToken);

    /// <summary>Returns also its experiment, when that is deleted with its last training.</summary>
    private static async Task<(Training Training, Experiment? Experiment)> RemoveAsync(
        long id, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        // The order of the locks is the same in every command that deletes trainings: presets, experiment, trainings by their ids.
        var presets = await unitOfWork.LockPresetsAsync(cancellationToken);
        var experiment = await unitOfWork.FindExperimentIdAsync(id, cancellationToken) is { } experimentId
            ? await unitOfWork.LockExperimentAsync(experimentId, cancellationToken)
            : null;
        var training = await unitOfWork.FindTrainingToDeleteAsync(id, cancellationToken)
            ?? throw new TrainingNotFoundException(id);
        var found = await TrainingToDelete.FindUsersAsync(training, presets, unitOfWork, cancellationToken);
        if (found.IsInUse)
        {
            throw new ModelInUseException(id, found.OpenSeriesIds, found.PresetNames, found.OpenTrainingNames);
        }

        found.Delete(unitOfWork);

        // After the lock of the experiment: somebody else cannot delete the last but one at the same time.
        if (experiment is null
            || (await unitOfWork.GetVariantsAsync(experiment.Id, cancellationToken)).Any(variant => variant.TrainingId != id))
        {
            return (training, null);
        }

        unitOfWork.Remove(experiment);
        return (training, experiment);
    }
}
