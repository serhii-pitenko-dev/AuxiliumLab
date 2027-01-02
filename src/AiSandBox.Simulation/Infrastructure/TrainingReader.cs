using AiSandBox.Simulation.Application.Commands.StartLiveRun;
using AiSandBox.Simulation.Application.Commands.StartTraining;
using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetTraining;
using AiSandBox.Simulation.Application.Queries.GetTrainingPoints;
using AiSandBox.Simulation.Application.Queries.ListModels;
using AiSandBox.Simulation.Application.Queries.ListTrainingIds;
using AiSandBox.Simulation.Application.Queries.ListTrainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class TrainingReader(DatabaseReader database)
    : IGetTrainingReader,
        IListTrainingsReader,
        IListTrainingIdsReader,
        IGetTrainingPointsReader,
        IListModelsReader,
        IStartedTrainingReader,
        IModelToPlayReader
{
    public Task<SavedTraining?> FindAsync(long id, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context => (await ReadAsync(
                context, context.Trainings.Where(training => training.Id == id), cancellationToken)).SingleOrDefault(),
            cancellationToken);

    public Task<SavedTrainingsPage> ListAsync(int skip, int take, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context => new SavedTrainingsPage(
                await ReadAsync(
                    context,
                    context.Trainings.OrderByDescending(training => training.Id).Skip(skip).Take(take),
                    cancellationToken),
                await context.Trainings.CountAsync(cancellationToken)),
            cancellationToken);

    public Task<IReadOnlyList<ListedTraining>> ListTrainingIdsAsync(CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<ListedTraining>>(async context => await context.Trainings
            .OrderByDescending(training => training.Id)
            .Select(training => new ListedTraining(training.Id, training.Name, training.State))
            .ToListAsync(cancellationToken));

    public Task<IReadOnlyList<TrainingPointFigures>?> FindPointsAsync(
        long trainingId, int after, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync<IReadOnlyList<TrainingPointFigures>?>(
            async context =>
            {
                if (!await context.Trainings.AnyAsync(training => training.Id == trainingId, cancellationToken))
                {
                    return null;
                }

                var points = await context.TrainingPoints
                    .Where(point => point.TrainingId == trainingId && point.Number > after)
                    .OrderBy(point => point.Number)
                    .ToListAsync(cancellationToken);
                return [.. points.Select(ToFigures)];
            },
            cancellationToken);

    /// <summary>Also used by the store of the unit tests.</summary>
    internal static TrainingPointFigures ToFigures(TrainingPoint point) => new()
    {
        Number = point.Number,
        Stage = point.Stage,
        RunningMilliseconds = point.RunningMilliseconds,
        TotalEpisodes = point.TotalEpisodes,
        TotalSteps = point.TotalSteps,
        Episodes = point.Episodes,
        Exits = point.Exits,
        Catches = point.Catches,
        TurnLimits = point.TurnLimits,
        Steps = point.Steps,
        Collisions = point.Collisions,
        Sides =
        [
            .. from side in new[] { ActorSide.Hero, ActorSide.Enemy }
               let figures = point.GetSide(side)
               where figures is not null
               select new PointSideFigures(
                   side, figures.RewardSum, figures.RewardEpisodes, figures.Randomness, figures.Prediction),
        ],
    };

    public Task<IReadOnlyList<ModelSummary>> ListModelsAsync(CancellationToken cancellationToken) =>
        database.ReadAsync<IReadOnlyList<ModelSummary>>(async context =>
        {
            var trainings = await SelectEnded(context)
                .Where(training => training.HeroModelStage != null || training.EnemyModelStage != null)
                .OrderByDescending(training => training.Id)
                .Select(training => new
                {
                    training.Id,
                    training.Name,
                    training.Settings,
                    training.State,
                    training.HeroModelStage,
                    training.EnemyModelStage,
                })
                .ToListAsync(cancellationToken);
            return
            [
                .. from training in trainings
                   from side in new[] { ActorSide.Hero, ActorSide.Enemy }
                   where (side == ActorSide.Hero ? training.HeroModelStage : training.EnemyModelStage) is not null
                   select new ModelSummary(
                       training.Id,
                       training.Name,
                       side,
                       training.Settings.GetVisionRadius(side),
                       SeesEnemies: training.Settings.HasEnemies,
                       TrainingFailed: training.State == TrainingState.Failed),
            ];
        });

    public Task<StartedTraining?> FindStartedAsync(string requestKey, CancellationToken cancellationToken) =>
        database.ReadAsync(context => context.Trainings
            .Where(training => training.RequestKey == requestKey)
            .Select(training => new StartedTraining(training.Id, training.Name, training.Seed, false))
            .SingleOrDefaultAsync(cancellationToken));

    public Task<ModelToPlay?> FindModelToPlayAsync(long id, ActorSide side, CancellationToken cancellationToken) =>
        database.ReadSnapshotAsync(
            async context => await SelectEnded(context)
                .Where(training => training.Id == id
                    && (side == ActorSide.Hero ? training.HeroModelStage : training.EnemyModelStage) != null)
                .Select(training => new { training.Name, training.Settings })
                .SingleOrDefaultAsync(cancellationToken) is { } found
                ? new ModelToPlay(
                    found.Name,
                    found.Settings.GetVisionRadius(side),
                    await context.Models.SingleOrDefaultAsync(
                        model => model.TrainingId == id && model.Side == side, cancellationToken))
                : null,
            cancellationToken);

    /// <summary>Everything that the queries know of a training. Called in a snapshot, so that the queue is of the same moment.</summary>
    internal static async Task<IReadOnlyList<SavedTraining>> ReadAsync(
        SimulationDbContext context, IQueryable<Training> selected, CancellationToken cancellationToken) =>
        await AddPlacesAsync(context, await Project(context, selected).ToListAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Only their models can be chosen, those with a stage. The same as those with a radius in <see cref="Training.GetModelRadius"/>.
    /// </summary>
    private static IQueryable<Training> SelectEnded(SimulationDbContext context) => context.Trainings.Where(training =>
        training.State == TrainingState.Completed || training.State == TrainingState.Failed);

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

    private static IQueryable<SavedTraining> Project(SimulationDbContext context, IQueryable<Training> selected) =>
        selected.Select(training => new SavedTraining
        {
            Id = training.Id,
            Name = training.Name,
            Experiment = context.Experiments
                .Where(experiment => experiment.Id == training.ExperimentId)
                .Select(experiment => new TrainingExperiment(experiment.Id, experiment.Name, training.Variant!.Value))
                .FirstOrDefault(),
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
                    LatestCaught = stage.LatestCaught,
                    LatestSteps = stage.LatestSteps,
                    LatestCollisions = stage.LatestCollisions,
                    GamesWithFewerEnemies = stage.GamesWithFewerEnemies,
                    RunningTime = stage.RunningTime,
                })
                .ToList(),
            Trainer = training.Trainer,
            Created = training.Created,
            Started = training.Started,
            Ended = training.Ended,
            ThresholdNotReached = training.ThresholdNotReached,
            Failure = training.Failure,
            HeroLearnings = training.HeroLearnings,
            EnemyLearnings = training.EnemyLearnings,
            HeroModelStage = training.HeroModelStage,
            EnemyModelStage = training.EnemyModelStage,

            // At most one side plays with a saved model.
            OpponentName = context.Trainings
                .Where(other => other.Id == training.Settings.ModelId || other.Id == training.Settings.Enemies.ModelId)
                .Select(other => other.Name)
                .FirstOrDefault(),
            DeletedOpponentName = training.DeletedOpponentName,
            Points = context.TrainingPoints.Count(point => point.TrainingId == training.Id),
        });
}
