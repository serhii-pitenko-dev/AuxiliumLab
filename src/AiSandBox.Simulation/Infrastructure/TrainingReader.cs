using AiSandBox.Simulation.Application.Commands.StartLiveRun;
using AiSandBox.Simulation.Application.Commands.StartTraining;
using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetTraining;
using AiSandBox.Simulation.Application.Queries.ListModels;
using AiSandBox.Simulation.Application.Queries.ListTrainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class TrainingReader(DatabaseReader database)
    : IGetTrainingReader, IListTrainingsReader, IListModelsReader, IStartedTrainingReader, IModelToPlayReader
{
    public Task<SavedTraining?> FindAsync(long id, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context =>
            {
                var found = await Project(context.Trainings.Where(training => training.Id == id))
                    .SingleOrDefaultAsync(cancellationToken);
                return found is null ? null : (await AddPlacesAsync(context, [found], cancellationToken))[0];
            },
            cancellationToken);

    public Task<SavedTrainingsPage> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context =>
            {
                var page = await Project(context.Trainings.OrderByDescending(training => training.Id).Skip(skip).Take(take))
                    .ToListAsync(cancellationToken);
                return new SavedTrainingsPage(
                    await AddPlacesAsync(context, page, cancellationToken),
                    await context.Trainings.CountAsync(cancellationToken));
            },
            cancellationToken);

    public Task<IReadOnlyList<ModelSummary>> ListModelsAsync(CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<ModelSummary>>(async context => await SelectWithModel(context)
            .OrderByDescending(training => training.Id)
            .Select(training => new ModelSummary(
                training.Id,
                training.Name,
                training.Settings.VisionRadius,
                training.State == TrainingState.Failed))
            .ToListAsync(cancellationToken));

    public Task<StartedTraining?> FindStartedAsync(string requestKey, CancellationToken cancellationToken) =>
        database.ReadAsync(context => context.Trainings
            .Where(training => training.RequestKey == requestKey)
            .Select(training => new StartedTraining(training.Id, training.Name, training.Seed, false))
            .SingleOrDefaultAsync(cancellationToken));

    public Task<ModelToPlay?> FindModelToPlayAsync(long id, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context => await SelectWithModel(context)
                .Where(training => training.Id == id)
                .Select(training => new { training.Name, training.Settings.VisionRadius })
                .SingleOrDefaultAsync(cancellationToken) is { } found
                ? new ModelToPlay(
                    found.Name,
                    found.VisionRadius,
                    await context.Models.SingleOrDefaultAsync(model => model.TrainingId == id, cancellationToken))
                : null,
            cancellationToken);

    /// <summary>The trainings whose model can be chosen, the same as those with a <see cref="Training.ModelRadius"/>.</summary>
    private static IQueryable<Training> SelectWithModel(SimulationDbContext context) => context.Trainings.Where(training =>
        (training.State == TrainingState.Completed || training.State == TrainingState.Failed)
        && training.Stages.Any(stage =>
            stage.State == TrainingStageState.Reached || stage.State == TrainingStageState.NotReached));

    private static async Task<IReadOnlyList<SavedTraining>> AddPlacesAsync(
        SimulationDbContext context, IReadOnlyList<SavedTraining> trainings, CancellationToken cancellationToken)
    {
        if (trainings.All(training => training.State != TrainingState.Queued))
        {
            return trainings;
        }

        var queue = await context.ReadQueueAsync(cancellationToken);
        return [.. trainings.Select(training => training with { Queue = queue.Find(QueueItemKind.Training, training.Id) })];
    }

    private static IQueryable<SavedTraining> Project(IQueryable<Training> selected) =>
        selected.Select(training => new SavedTraining
        {
            Id = training.Id,
            Name = training.Name,
            State = training.State,
            Settings = training.Settings,
            Seed = training.Seed,
            Stages = training.Stages
                .OrderBy(stage => stage.Number)
                .Select(stage => new SavedStage
                {
                    Number = stage.Number,
                    Settings = stage.Settings,
                    Games = stage.Games,
                    StepsPerGame = stage.StepsPerGame,
                    State = stage.State,
                    Episodes = stage.Episodes,
                    LatestEpisodes = stage.LatestEpisodes,
                    LatestWon = stage.LatestWon,
                    LatestWonSteps = stage.LatestWonSteps,
                    RunningTime = stage.RunningTime,
                })
                .ToList(),
            Trainer = training.Trainer,
            Created = training.Created,
            Started = training.Started,
            Ended = training.Ended,
            ThresholdNotReached = training.ThresholdNotReached,
            Failure = training.Failure,
        });
}
