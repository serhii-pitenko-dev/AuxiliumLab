using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Experiments;

/// <summary>
/// How trainings of an experiment are deleted when one of them can be running: first those that do not run, together, then the
/// run is ended and the state in the database decides about its training. All of it under the lock of the coordinator, so that
/// nothing starts in between.
/// </summary>
internal sealed class VariantDeletion(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    LiveRunKeeper liveRuns,
    ILogger<VariantDeletion> logger)
{
    /// <param name="id">Of the experiment.</param>
    /// <param name="includesEnded">
    /// False: trainings that have ended are kept, also one that ends by itself before it is ended.
    /// </param>
    /// <param name="cancellationToken">Ends only the waiting for the lock.</param>
    /// <exception cref="ExperimentNotFoundException">There is no such experiment.</exception>
    /// <exception cref="ExperimentInUseException">Nothing was deleted, and the running training goes on.</exception>
    /// <exception cref="ExperimentPartlyDeletedException">Only the training that had run is left.</exception>
    public Task ExecuteAsync(long id, bool includesEnded, CancellationToken cancellationToken)
    {
        return coordinator.ExecuteAsync(
            async () =>
            {
                var first = await DeleteAsync(id, state => state != TrainingState.Running && IsIncluded(state));
                if (first.Experiment is null)
                {
                    throw new ExperimentNotFoundException(id);
                }

                if (first.InUse.Count > 0)
                {
                    throw new ExperimentInUseException(id, first.InUse);
                }

                if (first.Running.Count == 0)
                {
                    return;
                }

                // Only one can have a run. Another one would be saved as running by a choice of the worker that was given up.
                foreach (var running in first.Running)
                {
                    await coordinator.CancelRunAsync(QueueItemKind.Training, running);
                }

                // Who is still saved as running was ended here. The others have ended by themselves. The experiment itself can be
                // gone by a deletion that was given up and committed only now: then there is nothing left to do.
                var last = await DeleteAsync(id, IsIncluded);
                if (last.InUse.Count > 0)
                {
                    throw new ExperimentPartlyDeletedException(id, last.InUse[0]);
                }
            },
            cancellationToken);

        bool IsIncluded(TrainingState state) =>
            includesEnded || state is TrainingState.Queued or TrainingState.Running;
    }

    /// <summary>One transaction. Deletes nothing when a model of one of the trainings is in use.</summary>
    private async Task<Result> DeleteAsync(long id, Func<TrainingState, bool> isIncluded)
    {
        var result = await database.ChangeAsync(
            (unitOfWork, token) => DeleteAsync(id, isIncluded, unitOfWork, token));
        if (result.Deleted.Count > 0)
        {
            coordinator.NoticeChange();
        }

        foreach (var training in result.Deleted)
        {
            liveRuns.NoticeDeletedModel(training.Id);
            logger.Cancelled(training);
        }

        if (result is { Experiment: { } experiment, IsExperimentDeleted: true })
        {
            logger.Deleted(experiment);
        }

        return result;
    }

    private static async Task<Result> DeleteAsync(
        long id, Func<TrainingState, bool> isIncluded, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        // The order of the locks is the same in every command that deletes trainings: presets, experiment, trainings by their ids.
        var presets = await unitOfWork.LockPresetsAsync(cancellationToken);
        if (await unitOfWork.LockExperimentAsync(id, cancellationToken) is not { } experiment)
        {
            return new Result(null, false, [], [], []);
        }

        var variants = await unitOfWork.GetVariantsAsync(id, cancellationToken);
        var running = variants.Where(variant => variant.State == TrainingState.Running)
            .Select(variant => variant.TrainingId).ToList();
        var trainings = new List<Training>();
        foreach (var variant in variants.Where(variant => isIncluded(variant.State)))
        {
            // The state after the lock counts: a save that was given up can have been committed in between.
            var training = await unitOfWork.FindTrainingToDeleteAsync(variant.TrainingId, cancellationToken)
                ?? throw new InvalidOperationException($"Training {variant.TrainingId} of a locked experiment is gone.");
            if (isIncluded(training.State))
            {
                trainings.Add(training);
            }
            else if (training.State == TrainingState.Running)
            {
                running.Add(training.Id);
            }
        }

        // After all locks: now nothing new can use one of the models.
        var found = new List<(Training Training, TrainingToDelete ToDelete)>();
        foreach (var training in trainings)
        {
            found.Add((training, await TrainingToDelete.FindUsersAsync(training, presets, unitOfWork, cancellationToken)));
        }

        var inUse = found.Where(item => item.ToDelete.IsInUse)
            .Select(item => new VariantInUse(
                item.Training.Id,
                item.Training.Variant!.Value,
                item.Training.Name,
                item.ToDelete.OpenSeriesIds,
                item.ToDelete.PresetNames,
                item.ToDelete.OpenTrainingNames))
            .ToList();
        if (inUse.Count > 0)
        {
            return new Result(experiment, false, [], inUse, running);
        }

        foreach (var (_, toDelete) in found)
        {
            toDelete.Delete(unitOfWork);
        }

        var isLast = trainings.Count == variants.Count;
        if (isLast)
        {
            unitOfWork.Remove(experiment);
        }

        return new Result(experiment, isLast, trainings, [], running);
    }

    /// <param name="Experiment">Null when there is none.</param>
    /// <param name="InUse">When there are some, nothing was deleted.</param>
    /// <param name="Running">The ids of the trainings that were saved as running.</param>
    private sealed record Result(
        Experiment? Experiment,
        bool IsExperimentDeleted,
        IReadOnlyList<Training> Deleted,
        IReadOnlyList<VariantInUse> InUse,
        IReadOnlyList<long> Running);
}
