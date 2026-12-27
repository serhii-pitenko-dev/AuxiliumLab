using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>Has what every run of a training needs, so that <see cref="QueueCoordinator"/> does not have to know it.</summary>
internal sealed class TrainingRunFactory(
    SeriesDatabase database,
    ITrainer trainer,
    IDecisionService brains,
    IModelInputs modelInputs,
    ITrainedModelLoader modelLoader,
    RunningTimeLeft timeLeft,
    TimeProvider timeProvider,
    ILogger<TrainingRun> logger,
    ILogger<EpisodeRunner> episodeLogger)
{
    /// <param name="training">Was just saved as running.</param>
    /// <param name="opponentModel">The one that its opponent needs. Null when it needs none, and when it is missing.</param>
    public TrainingRun Start(Training training, SavedModel? opponentModel = null) => new(
        training, opponentModel, database, trainer, brains, modelInputs, modelLoader, timeLeft, timeProvider, logger,
        episodeLogger);
}
