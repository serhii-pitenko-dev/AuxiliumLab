using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>Has what every run of a training needs, so that <see cref="QueueCoordinator"/> does not have to know it.</summary>
internal sealed class TrainingRunFactory(
    SeriesDatabase database,
    ITrainer trainer,
    IModelInputs modelInputs,
    ITrainedModelLoader modelLoader,
    TimeProvider timeProvider,
    ILogger<TrainingRun> logger,
    ILogger<EpisodeRunner> episodeLogger)
{
    /// <param name="training">Was just saved as running.</param>
    public TrainingRun Start(Training training) => new(
        training, database, trainer, modelInputs, modelLoader, timeProvider, logger, episodeLogger);
}
