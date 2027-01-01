using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StartTraining;

internal sealed class StartTrainingHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    IStartedTrainingReader startedTrainings,
    ITrainer trainer,
    TimeProvider timeProvider,
    ILogger<StartTrainingHandler> logger) : IStartTraining
{
    public async Task<StartedTraining> ExecuteAsync(StartTrainingCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // First of all: a repeated start gets its training, also when the trainer is off by now.
        if (command.RequestKey is { } key
            && await database.ReadAsync(token => startedTrainings.FindStartedAsync(key, token), cancellationToken)
                is { } earlier)
        {
            return earlier;
        }

        // After the key: a repeated start is never refused. Before the trainer: what is wrong is said also when that is off.
        TrainingSettingsValidator.Check(command);

        // Without the lock: other commands do not have to wait for its answer.
        if (!(await trainer.GetStatusAsync(cancellationToken)).IsReachable)
        {
            throw new TrainerNotAvailableException("it cannot be reached");
        }

        return await coordinator.ExecuteAsync(
            async () =>
            {
                try
                {
                    return await FindOrCreateAsync(command);
                }
                catch (RequestKeyTakenException)
                {
                    // As at the start of a series: the save of an earlier start that was given up was committed only now.
                    return await FindOrCreateAsync(command);
                }
            },
            cancellationToken);
    }

    private async Task<StartedTraining> FindOrCreateAsync(StartTrainingCommand command)
    {
        var (training, isNew) = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            if (command.RequestKey is { } key
                && await unitOfWork.FindTrainingByRequestKeyAsync(key, token) is { } earlier)
            {
                return (earlier, false);
            }

            var created = await CreateAsync(command, unitOfWork, token);
            unitOfWork.Add(created);
            return (created, true);
        });
        if (isNew)
        {
            logger.Accepted(training);
        }

        return new StartedTraining(training.Id, training.Name, training.Seed, isNew);
    }

    private async Task<Training> CreateAsync(
        StartTrainingCommand command, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        command = command with { Settings = await AddRadiusOfModelAsync(command, unitOfWork, cancellationToken) };
        var endOfQueue = await unitOfWork.GetEndOfQueueAsync(cancellationToken);
        while (true)
        {
            var created = Training.Create(
                await unitOfWork.GetNextTrainingIdAsync(cancellationToken), command, endOfQueue, timeProvider.GetUtcNow());
            if (!await unitOfWork.IsNameTakenAsync(created, cancellationToken))
            {
                return created;
            }

            if (command.Name is not null)
            {
                throw new TrainingNameTakenException();
            }

            // Somebody has given the default name with this id to another training. The next id has another name.
        }
    }

    /// <summary>What is saved, with the vision radius of the model that the opponent plays with, when there is one.</summary>
    private static async Task<TrainingSettings> AddRadiusOfModelAsync(
        StartTrainingCommand command, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var settings = TrainingSettingsValidator.ToSaved(command.Settings);
        var enemies = settings.Enemies;
        var used = await ModelsToUse.FindAsync(unitOfWork, settings.ModelId, enemies.ModelId, cancellationToken);
        return settings with
        {
            VisionRadius = used.GetRadiusOfHero(settings.ModelId, settings.VisionRadius, command.UseRadiusOfModel),
            Enemies = enemies with
            {
                VisionRadius = used.GetRadiusOfEnemies(enemies.ModelId, enemies.VisionRadius, command.UseRadiusOfModel),
            },
        };
    }
}
