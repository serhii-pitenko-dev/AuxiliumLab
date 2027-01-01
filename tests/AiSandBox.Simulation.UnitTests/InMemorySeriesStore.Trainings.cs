using System.Reflection;
using AiSandBox.Simulation.Application;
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
using AiSandBox.Simulation.Infrastructure;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The trainings and their models. The revision tells whether somebody else has saved.</summary>
internal sealed partial class InMemorySeriesStore
    : IGetTrainingReader,
        IListTrainingsReader,
        IListTrainingIdsReader,
        IGetTrainingPointsReader,
        IListModelsReader,
        IStartedTrainingReader,
        IModelToPlayReader
{
    private static readonly FieldInfo StagesField =
        typeof(Training).GetField("stages", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly Dictionary<long, Training> trainings = [];
    private readonly Dictionary<(long TrainingId, ActorSide Side), SavedModel> models = [];
    private readonly SortedDictionary<(long TrainingId, int Number), TrainingPoint> points = [];
    private long lastTrainingId;

    /// <summary>A copy of the saved training, null when there is none.</summary>
    public Training? FindTraining(long id)
    {
        lock (gate)
        {
            return trainings.TryGetValue(id, out var training) ? CopyTraining(training) : null;
        }
    }

    public SavedModel? FindModel(long trainingId, ActorSide side = ActorSide.Hero)
    {
        lock (gate)
        {
            return models.GetValueOrDefault((trainingId, side));
        }
    }

    /// <summary>In their order.</summary>
    public IReadOnlyList<TrainingPoint> GetPoints(long trainingId)
    {
        lock (gate)
        {
            return [.. points.Values.Where(point => point.TrainingId == trainingId)];
        }
    }

    public Task UntilTrainingStateAsync(long id, TrainingState state) => watch.UntilAsync(
        () => FindTraining(id)?.State == state, $"training {id} is {state}");

    Task<SavedTraining?> IGetTrainingReader.FindAsync(long id, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(trainings.TryGetValue(id, out var training) ? ToSavedTraining(training) : null);
        }
    }

    Task<SavedTrainingsPage> IListTrainingsReader.ListAsync(int skip, int take, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(new SavedTrainingsPage(
                [
                    .. trainings.Values.OrderByDescending(training => training.Id).Skip(skip).Take(take)
                        .Select(ToSavedTraining),
                ],
                trainings.Count));
        }
    }

    public Task<IReadOnlyList<ListedTraining>> ListTrainingIdsAsync(CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<ListedTraining>>(
            [
                .. trainings.Values.OrderByDescending(training => training.Id)
                    .Select(training => new ListedTraining(training.Id, training.Name, training.State)),
            ]);
        }
    }

    Task<IReadOnlyList<TrainingPointFigures>?> IGetTrainingPointsReader.FindPointsAsync(
        long trainingId, int after, CancellationToken cancellationToken)
    {
        CheckAvailable();
        return Task.FromResult<IReadOnlyList<TrainingPointFigures>?>(FindTraining(trainingId) is null
            ? null
            : [.. GetPoints(trainingId).Where(point => point.Number > after).Select(TrainingReader.ToFigures)]);
    }

    Task<IReadOnlyList<ModelSummary>> IListModelsReader.ListModelsAsync(CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<ModelSummary>>(
            [
                .. trainings.Values.OrderByDescending(training => training.Id)
                    .SelectMany(training => ToSavedTraining(training).ToProgress(null).Sides
                        .Where(side => side.HasUsableModel)
                        .Select(side => new ModelSummary(
                            training.Id,
                            training.Name,
                            side.Side,
                            training.Settings.GetVisionRadius(side.Side),
                            training.Settings.Enemies.Count > 0,
                            training.State == TrainingState.Failed))),
            ]);
        }
    }

    Task<StartedTraining?> IStartedTrainingReader.FindStartedAsync(string requestKey, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(trainings.Values.SingleOrDefault(item => item.RequestKey == requestKey) is { } found
                ? new StartedTraining(found.Id, found.Name, found.Seed, false)
                : null);
        }
    }

    Task<ModelToPlay?> IModelToPlayReader.FindModelToPlayAsync(
        long id, ActorSide side, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(trainings.GetValueOrDefault(id) is { } training && training.GetModelRadius(side) is { } radius
                ? new ModelToPlay(training.Name, radius, models.GetValueOrDefault((id, side)))
                : null);
        }
    }

    /// <summary>Damages the saved model, or removes it.</summary>
    public void SetModelFile(long trainingId, byte[]? onnx, ActorSide side = ActorSide.Hero)
    {
        lock (gate)
        {
            var model = models[(trainingId, side)];
            models.Remove((trainingId, side));
            if (onnx is not null)
            {
                models.Add((trainingId, side), new SavedModel(trainingId, side, model.Stage, model.InputVersion, onnx));
            }
        }
    }

    /// <summary>Called under the lock.</summary>
    private string? GetModelName(long? modelId) =>
        modelId is { } id ? trainings.GetValueOrDefault(id)?.Name : null;

    private static Training CopyTraining(Training training)
    {
        var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var copy = (Training)clone.Invoke(training, null)!;
        StagesField.SetValue(
            copy, training.Stages.Select(stage => (TrainingStage)clone.Invoke(stage, null)!).ToList());
        return copy;
    }

    /// <summary>Called under the lock.</summary>
    private QueueOrder GetQueue() => new(
    [
        .. rows.Values.Select(row => row.Series)
            .Where(series => series.State is SeriesState.Queued or SeriesState.Running or SeriesState.Interrupted)
            .Select(series => new QueueEntry(
                QueueItemKind.Series,
                series.Id,
                null,
                series.QueuePosition,
                series.State switch
                {
                    SeriesState.Running => QueueHolderState.Running,
                    SeriesState.Interrupted => QueueHolderState.Interrupted,
                    _ => null,
                })),
        .. trainings.Values
            .Where(training => training.State is TrainingState.Queued or TrainingState.Running)
            .Select(training => new QueueEntry(
                QueueItemKind.Training,
                training.Id,
                training.Name,
                training.QueuePosition,
                training.State == TrainingState.Running ? QueueHolderState.Running : null)),
    ]);

    /// <summary>Called under the lock.</summary>
    private SavedTraining ToSavedTraining(Training training) => new()
    {
        Id = training.Id,
        Name = training.Name,
        Experiment = training.ExperimentId is { } experimentId
            ? new TrainingExperiment(experimentId, experiments[experimentId].Name, training.Variant!.Value)
            : null,
        State = training.State,
        Settings = training.Settings,
        Seed = training.Seed,
        Stages =
        [
            .. training.Stages.Select(stage => new SavedStage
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
            }),
        ],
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
        OpponentName = GetModelName(training.Settings.ModelId ?? training.Settings.Enemies.ModelId),
        DeletedOpponentName = training.DeletedOpponentName,
        Points = points.Keys.Count(key => key.TrainingId == training.Id),
        Queue = GetQueue().Find(QueueItemKind.Training, training.Id),
    };

    private sealed partial class UnitOfWork
    {
        private readonly Dictionary<long, (Training Training, long Revision)> loadedTrainings = [];
        private readonly List<Training> addedTrainings = [];
        private readonly List<Training> removedTrainings = [];
        private readonly List<(SavedModel Model, bool IsFirst)> addedModels = [];
        private readonly List<TrainingPoint> addedPoints = [];

        public Task<QueueContent> GetOpenAsync(CancellationToken cancellationToken) => ReadQueueAsync(
            [SeriesState.Running, SeriesState.Interrupted, SeriesState.Queued],
            [TrainingState.Running, TrainingState.Queued]);

        public Task<QueueContent> GetRunningAsync(CancellationToken cancellationToken) =>
            ReadQueueAsync([SeriesState.Running], [TrainingState.Running]);

        public Task<Training?> FindTrainingAsync(long id, CancellationToken cancellationToken) =>
            Task.FromResult(LoadTrainings(training => training.Id == id).SingleOrDefault());

        // The locks of the rows are a matter of the real database.
        public Task<Training?> FindModelToUseAsync(long trainingId, CancellationToken cancellationToken) =>
            FindTrainingAsync(trainingId, cancellationToken);

        public Task<Training?> FindTrainingToDeleteAsync(long id, CancellationToken cancellationToken) =>
            FindTrainingAsync(id, cancellationToken);

        public Task<SavedModel?> FindModelAsync(
            long trainingId, ActorSide side, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.FindModel(trainingId, side));
        }

        public Task<Training?> FindTrainingByRequestKeyAsync(string requestKey, CancellationToken cancellationToken) =>
            Task.FromResult(LoadTrainings(training => training.RequestKey == requestKey).SingleOrDefault());

        public Task<bool> IsNameTakenAsync(Training training, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                return Task.FromResult(HasOtherWithName(training));
            }
        }

        public Task<long> GetNextTrainingIdAsync(CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(Interlocked.Increment(ref store.lastTrainingId));
        }

        public Task<IReadOnlyList<Series>> GetByModelAsync(long modelId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Series>>(
            [
                .. Load(rows => rows.Where(row => row.Series.Settings.ModelId == modelId
                    || row.Series.Settings.Enemies.ModelId == modelId)).OrderBy(series => series.Id),
            ]);

        public Task<IReadOnlyList<Training>> GetTrainingsByModelAsync(long modelId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Training>>(
            [
                .. LoadTrainings(training => training.Settings.ModelId == modelId
                    || training.Settings.Enemies.ModelId == modelId).OrderBy(training => training.Id),
            ]);

        public void Add(Training training) => addedTrainings.Add(training);

        public void Remove(Training training) => removedTrainings.Add(training);

        public void SetModel(SavedModel model, bool isFirst) => addedModels.Add((model, isFirst));

        public void AddPoints(IReadOnlyCollection<TrainingPoint> points) => addedPoints.AddRange(points);

        private Task<QueueContent> ReadQueueAsync(SeriesState[] seriesStates, TrainingState[] trainingStates) => ReadAsync(
            seriesStates,
            () =>
            {
                lock (store.gate)
                {
                    return new QueueContent(
                        LoadByStates(seriesStates), LoadTrainings(training => trainingStates.Contains(training.State)));
                }
            });

        private List<Training> LoadTrainings(Func<Training, bool> matches)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                var found = new List<Training>();
                foreach (var row in store.trainings.Values.Where(matches)
                    .OrderBy(training => training.QueuePosition).ThenBy(training => training.Id))
                {
                    if (!loadedTrainings.TryGetValue(row.Id, out var item))
                    {
                        item = (CopyTraining(row), row.Revision);
                        loadedTrainings.Add(row.Id, item);
                    }

                    found.Add(item.Training);
                }

                return found;
            }
        }

        private IEnumerable<Training> GetChangedTrainings() => loadedTrainings.Values
            .Where(item => item.Training.Revision != item.Revision && !removedTrainings.Contains(item.Training))
            .Select(item => item.Training);

        private bool HasOtherWithName(Training training) => store.trainings.Values.Any(
            other => other.Id != training.Id && other.NormalizedName == training.NormalizedName);

        /// <summary>Called under the lock, before anything is changed.</summary>
        private void CheckTrainings(SeriesSave save)
        {
            foreach (var (id, (training, revision)) in loadedTrainings)
            {
                var isSaved = training.Revision != revision || removedTrainings.Contains(training);
                if (isSaved && store.trainings.GetValueOrDefault(id)?.Revision != revision)
                {
                    throw new DatabaseLostException("saved by somebody else");
                }
            }

            // The unique indexes.
            if (addedTrainings.Any(training => training.RequestKey is { } key
                && store.trainings.Values.Any(other => other.RequestKey == key)))
            {
                throw new RequestKeyTakenException();
            }

            if (save.Trainings.Any(HasOtherWithName))
            {
                throw new TrainingNameTakenException();
            }

            // The first model of a side inserts the row, a later one updates it.
            if (addedModels.Exists(
                item => item.IsFirst == store.models.ContainsKey((item.Model.TrainingId, item.Model.Side))))
            {
                throw new DatabaseLostException("the row of the model");
            }

            // The key and the reference of the table.
            if (addedPoints.Exists(point => store.points.ContainsKey((point.TrainingId, point.Number))
                || !store.trainings.ContainsKey(point.TrainingId)))
            {
                throw new InvalidOperationException("A point was saved twice, or without its training.");
            }
        }

        /// <summary>Called under the lock.</summary>
        private void CommitTrainings(SeriesSave save)
        {
            foreach (var training in save.Trainings)
            {
                store.trainings[training.Id] = CopyTraining(training);
            }

            foreach (var id in save.RemovedTrainings)
            {
                store.trainings.Remove(id);
                store.models.Remove((id, ActorSide.Hero));
                store.models.Remove((id, ActorSide.Enemy));
                foreach (var key in store.points.Keys.Where(key => key.TrainingId == id).ToList())
                {
                    store.points.Remove(key);
                }
            }

            foreach (var point in addedPoints)
            {
                store.points.Add((point.TrainingId, point.Number), point);
            }

            foreach (var (model, _) in addedModels)
            {
                store.models[(model.TrainingId, model.Side)] = model;
            }
        }
    }
}
