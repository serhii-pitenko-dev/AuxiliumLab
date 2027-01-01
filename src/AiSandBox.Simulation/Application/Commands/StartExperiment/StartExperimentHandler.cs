using AiSandBox.Simulation.Application.Experiments;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StartExperiment;

internal sealed class StartExperimentHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    IStartedExperimentReader startedExperiments,
    ITrainer trainer,
    TimeProvider timeProvider,
    ILogger<StartExperimentHandler> logger) : IStartExperiment
{
    public async Task<StartedExperiment> ExecuteAsync(
        StartExperimentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The same order as at the start of a training, and for the same reasons.
        if (await FindEarlierAsync(command, cancellationToken) is { } earlier)
        {
            return earlier;
        }

        var valid = ExperimentValidator.Check(command);
        if (!(await trainer.GetStatusAsync(cancellationToken)).IsReachable)
        {
            // The same start can have been saved while this one waited for the answer.
            return await FindEarlierAsync(command, cancellationToken)
                ?? throw new TrainerNotAvailableException("it cannot be reached");
        }

        return await coordinator.ExecuteAsync(
            async () =>
            {
                try
                {
                    return await FindOrCreateAsync(command, valid);
                }
                catch (Exception refused) when (refused is RequestKeyTakenException or ExperimentNameRefusedException
                    or ExperimentNameTakenException or TrainingNameTakenException)
                {
                    // The save of an earlier start that was given up was committed only now. When it was this one, its experiment
                    // is there and its names are no reason to refuse; otherwise an automatic name gets the next number.
                    return await FindOrCreateAsync(command, valid);
                }
            },
            cancellationToken);
    }

    private async Task<StartedExperiment?> FindEarlierAsync(
        StartExperimentCommand command, CancellationToken cancellationToken) =>
        command.RequestKey is { } key
            ? await database.ReadAsync(token => startedExperiments.FindStartedAsync(key, token), cancellationToken)
            : null;

    private async Task<StartedExperiment> FindOrCreateAsync(StartExperimentCommand command, ValidExperiment valid)
    {
        var (started, created) = await database.ChangeAsync<(StartedExperiment, NewExperiment?)>(async (unitOfWork, token) =>
        {
            if (command.RequestKey is { } key
                && await unitOfWork.FindStartedExperimentAsync(key, token) is { } earlier)
            {
                return (earlier, null);
            }

            var (experiment, trainings) = await CreateAsync(command, valid, unitOfWork, token);
            unitOfWork.Add(experiment);
            foreach (var training in trainings)
            {
                unitOfWork.Add(training);
            }

            return (
                new StartedExperiment(experiment.Id, experiment.Name, command.Seed, true),
                new NewExperiment(experiment, trainings));
        });
        if (created is not null)
        {
            logger.Accepted(created.Experiment);
            foreach (var training in created.Trainings)
            {
                logger.Accepted(training);
            }
        }

        return started;
    }

    private async Task<NewExperiment> CreateAsync(
        StartExperimentCommand command,
        ValidExperiment valid,
        ISeriesUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        var used = await ModelsToUse.FindAsync(
            unitOfWork, [.. valid.Settings.Select(item => (item.ModelId, item.Enemies.ModelId))], cancellationToken);
        var settings = ExperimentValidator.ForEachVariant(
            command.VaryingSettings,
            valid.Settings.Zip(used, command.Variants),
            variant => variant.Second.AddRadiusTo(variant.First, variant.Third.UseRadiusOfModel));

        var now = timeProvider.GetUtcNow();
        var experiment = await CreateExperimentAsync(command, valid, now, unitOfWork, cancellationToken);
        var endOfQueue = await unitOfWork.GetEndOfQueueAsync(cancellationToken);
        var trainings = new List<Training>();
        foreach (var (index, item) in settings.Index())
        {
            // Ids in the order of the variants: they decide when somebody else has got the same place.
            var id = await unitOfWork.GetNextTrainingIdAsync(cancellationToken);
            trainings.Add(Training.CreateVariant(
                id, experiment, index + 1, item, valid.Stages, command.Seed, endOfQueue + index, now));
        }

        return new NewExperiment(experiment, trainings);
    }

    /// <summary>With a name that is free, as those of its trainings are.</summary>
    /// <exception cref="ExperimentNameTakenException">One made from the name of the command is taken.</exception>
    private static async Task<Experiment> CreateExperimentAsync(
        StartExperimentCommand command,
        ValidExperiment valid,
        DateTimeOffset now,
        ISeriesUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var created = Experiment.Create(
                await unitOfWork.GetNextExperimentIdAsync(cancellationToken), command, valid, now);
            var isTaken = await unitOfWork.IsNameTakenAsync(created, cancellationToken);
            var takenByTraining = isTaken
                ? null
                : await unitOfWork.FindNameOfTrainingAsync(
                    [.. Enumerable.Range(1, created.VariantCount).Select(created.GetNameOfVariant)], cancellationToken);
            if (!isTaken && takenByTraining is null)
            {
                return created;
            }

            if (command.Name is not null)
            {
                throw new ExperimentNameTakenException(takenByTraining ?? created.Name, isOfTraining: !isTaken);
            }

            // As with a training: the next id has another name.
        }
    }

    private sealed record NewExperiment(Experiment Experiment, IReadOnlyList<Training> Trainings);
}
