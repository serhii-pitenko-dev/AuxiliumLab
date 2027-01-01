using System.Diagnostics;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// The run of a training that was saved as running: opens the trainer, plays the stages with it and saves the progress, and
/// the result of a stage together with the models. Started by <see cref="TrainingRunFactory"/>.
/// </summary>
internal sealed class TrainingRun : IQueueRun, IDisposable
{
    /// <summary>
    /// How long the trainer can be off or busy when it is the turn of the training. It can still be ending the work on the one
    /// before.
    /// </summary>
    internal static readonly TimeSpan TrainerLimit = TimeSpan.FromMinutes(1);

    internal static readonly TimeSpan TrainerRetryInterval = TimeSpan.FromSeconds(1);

    /// <summary>In a training with enemies the progress is saved at least so often, also when no side learns.</summary>
    internal static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(5);

    private readonly TrainingSettings settings;
    private readonly long seed;
    private readonly IReadOnlyList<TrainingStage> stages;
    private readonly SavedModel? opponentModel;
    private readonly SeriesDatabase database;
    private readonly ITrainer trainer;
    private readonly IDecisionService brains;
    private readonly IModelInputs modelInputs;
    private readonly ITrainedModelLoader modelLoader;
    private readonly RunningTimeLeft timeLeft;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<TrainingRun> logger;
    private readonly ILogger<EpisodeRunner> episodeLogger;

    private readonly CancellationTokenSource cancellation = new();

    /// <summary>
    /// Held during every save of this training, by the run or by <see cref="BetweenSavesAsync"/>. Not disposed: a command can
    /// still come after the end, and without its wait handle there is nothing to release.
    /// </summary>
    private readonly SemaphoreSlim saving = new(1, 1);

    /// <summary>Protects the fields below. Held only for a moment, never while something is awaited.</summary>
    private readonly Lock gate = new();

    private string? lostReason;
    private bool ending;
    private Task cancelling = Task.CompletedTask;

    // The fields below are used only by the run.

    private readonly PointRecorder recorder;
    private readonly LearningPace pace = new();

    /// <summary>
    /// Points that were made and are not saved yet. They go into the next save, whatever it saves, and leave the list when it has
    /// succeeded. After a save with an unknown outcome the database is lost and the run ends, so no point is sent twice.
    /// </summary>
    private readonly List<TrainingPoint> waitingPoints = [];

    /// <summary>When the running time was saved last, or its first stage started.</summary>
    private long lastSaveTime;

    /// <summary>The running time of all stages up to <see cref="lastSaveTime"/>.</summary>
    private TimeSpan savedRunningTime;

    /// <param name="training">Was just saved as running.</param>
    /// <param name="opponentModel">The one that its opponent needs. Null when it needs none, and when it is missing.</param>
    public TrainingRun(
        Training training,
        SavedModel? opponentModel,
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
        Id = training.Id;
        settings = training.Settings;
        seed = training.Seed;
        stages = training.Stages;
        this.opponentModel = opponentModel;
        this.database = database;
        this.trainer = trainer;
        this.brains = brains;
        this.modelInputs = modelInputs;
        this.modelLoader = modelLoader;
        this.timeLeft = timeLeft;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.episodeLogger = episodeLogger;
        recorder = new PointRecorder(Id, settings.Learns.GetSides());
        Completion = Task.Run(RunAsync);
    }

    public QueueItemKind Kind => QueueItemKind.Training;

    public long Id { get; }

    public Task<QueueRunEnd> Completion { get; }

    /// <summary>
    /// The training stays saved as running. There is nothing to resume, so the next start of the worker makes it failed.
    /// </summary>
    public void Shutdown() => End();

    public void Cancel() => End();

    public void LoseDatabase(string reason)
    {
        lock (gate)
        {
            lostReason ??= reason;
        }

        End();
    }

    /// <summary>
    /// For a command that changes the training without ending it: its save and those of the run come one after another. Otherwise
    /// one of the two would find the training changed by somebody else, which looks like a lost database.
    /// </summary>
    public async Task<T> BetweenSavesAsync<T>(Func<Task<T>> change)
    {
        await saving.WaitAsync();
        try
        {
            return await change();
        }
        finally
        {
            saving.Release();
        }
    }

    /// <summary>The run calls it itself after its end; nobody else has to.</summary>
    public void Dispose() => cancellation.Dispose();

    /// <summary>Ends games and exchange. Nothing is saved any more, except by a save that has already started.</summary>
    private void End()
    {
        lock (gate)
        {
            if (!ending)
            {
                ending = true;

                // Async, so that nothing of a game or of the trainer runs here.
                cancelling = cancellation.CancelAsync();
            }
        }
    }

    private async Task<QueueRunEnd> RunAsync()
    {
        // The worker has no trace, but the user finds the error in the log by one.
        using var trace = new Activity("Training").Start();
        using var scope = logger.BeginTraining(Id);
        try
        {
            await TrainAsync();
            return new QueueRunEnd(IsStillRunning: false);
        }
        catch (Exception exception)
        {
            return await EndByExceptionAsync(exception);
        }
        finally
        {
            timeLeft.Clear();
            Task pending;
            lock (gate)
            {
                // From now on there is nothing to end.
                ending = true;
                pending = cancelling;
            }

            _ = DisposeAfterCancellationAsync(pending);
        }
    }

    private async Task TrainAsync()
    {
        // Before the trainer is asked: without it the training fails anyway. Disposed after the last episode.
        using var opponent = LoadOpponent();
        await using var session = await OpenTrainerAsync();
        await SaveAsync(training => training.StartFirstStage(session.Start));
        lastSaveTime = timeProvider.GetTimestamp();

        var nextEpisode = 1;
        foreach (var stage in stages)
        {
            recorder.StartStage(stage.Number, stage.Settings.Episodes);
            await using var games = new TrainingGames(
                settings,
                seed,
                stage,
                nextEpisode,
                opponent,
                brains,
                modelInputs,
                recorder,
                episodeLogger,
                cancellation.Token);
            var saved = await PlayStageAsync(session, stage, games);
            logger.StageEnded(saved, stage.Number);
            if (saved.State != TrainingState.Running)
            {
                logger.Ended(saved);
                return;
            }

            nextEpisode = games.NextEpisode;
        }
    }

    /// <summary>Null when the opponent plays without a model.</summary>
    private ITrainedModel? LoadOpponent()
    {
        ActorSide? side = settings.ModelId is not null ? ActorSide.Hero
            : settings.Enemies.ModelId is not null ? ActorSide.Enemy
            : null;
        try
        {
            return side is { } given ? modelLoader.LoadSaved(opponentModel, settings.GetVisionRadius(given)) : null;
        }
        catch (ModelUnreadableException exception)
        {
            // Not that exception itself: with it the trainer would have failed.
            throw new InvalidOperationException("The opponent cannot play with its model.", exception);
        }
    }

    /// <exception cref="TrainerNotAvailableException">It was off or busy for the whole time.</exception>
    private async Task<ITrainerSession> OpenTrainerAsync()
    {
        var inputVersion = settings.GetInputVersion();
        var start = new TrainerStart(
            seed,
            inputVersion,
            [
                .. settings.Learns.GetSides().Select(side => new LearningSide(
                    side, modelInputs.GetSize(inputVersion, settings.GetVisionRadius(side)))),
            ],
            settings.LearningsPerPhase ?? 0);
        var firstTry = timeProvider.GetTimestamp();
        while (true)
        {
            try
            {
                return await trainer.OpenAsync(start, cancellation.Token);
            }
            catch (TrainerNotAvailableException) when (timeProvider.GetElapsedTime(firstTry) < TrainerLimit)
            {
                await Task.Delay(TrainerRetryInterval, timeProvider, cancellation.Token);
            }
        }
    }

    /// <summary>Plays and learns until the stage has its episodes. Returns the training with the saved result.</summary>
    private async Task<Training> PlayStageAsync(ITrainerSession session, TrainingStage stage, TrainingGames games)
    {
        var token = cancellation.Token;

        // Without enemies every message completes one decision of every game, and the stage ends only with a full rollout, so
        // there is never a rest. With enemies nobody knows before how many decisions a message completes.
        var rollout = stage.Games * stage.StepsPerGame;
        var trainerStage = rollout is { } decisions
            ? new TrainerStage(stage.Games, decisions, MinLastDecisions: decisions)
            : new TrainerStage(
                stage.Games, RolloutRules.DecisionsWithEnemies, RolloutRules.MinLastDecisionsWithEnemies);
        var answer = await session.StartStageAsync(trainerStage, await games.StartAsync(), token);
        pace.StartStage(
            stage.Settings.Episodes,
            stages.Where(other => other.Number > stage.Number).Sum(other => (long)other.Settings.Episodes),
            GetRunningTime());
        var ended = games.Counts.Episodes;
        PublishTimeLeft();
        for (var message = 1L; ; message++)
        {
            var step = await games.PlayAsync(answer.Actions);
            if (games.Counts.Episodes != ended)
            {
                // Before the trainer learns: its pause can be long, and these episodes are no longer missing.
                ended = games.Counts.Episodes;
                PublishTimeLeft();
            }

            var canEnd = stage.StepsPerGame is not { } length || message % length == 0;
            if (rollout is not null && canEnd)
            {
                // Before the trainer learns from the rollout, which can take a while.
                await SaveProgressAsync(games.Counts, answer.Learnings);
            }

            if (canEnd && games.Counts.Episodes >= stage.Settings.Episodes)
            {
                var trained = await session.FinishStageAsync(step, token);
                AddPoint(recorder.EndStage(trained.Learned, GetRunningTime()));
                return await FinishStageAsync(stage, games.Counts, trained);
            }

            answer = await session.StepAsync(step, token);
            AddPoint(recorder.EndMessage(answer.Learned, GetRunningTime()));
            if (answer.Learned.Count > 0)
            {
                pace.AddLearning(ended, GetRunningTime());
                PublishTimeLeft();
            }

            if (rollout is null && (answer.Learned.Count > 0
                || timeProvider.GetElapsedTime(lastSaveTime) >= ProgressInterval))
            {
                await SaveProgressAsync(games.Counts, answer.Learnings);
            }
        }

        void PublishTimeLeft() => timeLeft.Publish(Id, stage.Number, pace.GetTimeLeft(ended));
    }

    private void AddPoint(TrainingPoint? point)
    {
        if (point is not null)
        {
            waitingPoints.Add(point);
        }
    }

    private Task<Training> SaveProgressAsync(StageCounts counts, IReadOnlyDictionary<ActorSide, int> learnings)
    {
        var elapsed = GetTimeSinceLastSave();
        return SaveAsync(training =>
        {
            training.SetProgress(counts, elapsed);
            training.SetLearnings(learnings);
        });
    }

    /// <summary>
    /// Saves the result of the stage together with the models of the sides that have learned until now. Every model of the trainer
    /// has to be right, also one that is not saved: otherwise the models of the stage before stay.
    /// </summary>
    /// <exception cref="ModelUnreadableException">The trainer has sent a model that cannot be played with.</exception>
    private Task<Training> FinishStageAsync(TrainingStage stage, StageCounts counts, TrainerModels trained)
    {
        var models = settings.Learns.GetSides()
            .Select(side => CheckModel(side, stage, trained.Onnx[side]))
            .ToList()
            .FindAll(model => trained.Learnings[model.Side] > 0);
        var elapsed = GetTimeSinceLastSave();
        var now = timeProvider.GetUtcNow();
        return SaveAsync(
            training =>
            {
                training.SetProgress(counts, elapsed);
                training.SetLearnings(trained.Learnings);
                training.FinishStage(now);
            },
            models);
    }

    /// <exception cref="ModelUnreadableException">The trainer has sent a model that cannot be played with.</exception>
    private SavedModel CheckModel(ActorSide side, TrainingStage stage, byte[] onnx)
    {
        var inputVersion = settings.GetInputVersion();
        using var loaded = modelLoader.Load(new TrainedModelFile(onnx, settings.GetVisionRadius(side), inputVersion));
        return new SavedModel(Id, side, stage.Number, inputVersion, onnx);
    }

    private TimeSpan GetTimeSinceLastSave()
    {
        var now = timeProvider.GetTimestamp();
        var elapsed = timeProvider.GetElapsedTime(lastSaveTime, now);
        lastSaveTime = now;
        savedRunningTime += elapsed;
        return elapsed;
    }

    /// <summary>Of the whole training until now, also what is not saved yet.</summary>
    private TimeSpan GetRunningTime() => savedRunningTime + timeProvider.GetElapsedTime(lastSaveTime);

    /// <summary>One transaction, with the points that wait. Nothing is saved after the run was asked to end.</summary>
    /// <param name="change">Of the training.</param>
    /// <param name="models">Of a stage that this change finishes.</param>
    private Task<Training> SaveAsync(Action<Training> change, IReadOnlyList<SavedModel>? models = null) => BetweenSavesAsync(async () =>
    {
        cancellation.Token.ThrowIfCancellationRequested();

        // A copy: a save that is given up goes on in the background.
        TrainingPoint[] points = [.. waitingPoints];
        var saved = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            var training = await unitOfWork.FindTrainingAsync(Id, token)
                ?? throw new InvalidOperationException($"Training {Id} has a run, but it is not in the database.");

            // Before the change: afterwards the training knows only the new ones.
            var isFirst = (models ?? []).ToDictionary(
                model => model.Side, model => training.GetModelStage(model.Side) is null);
            change(training);
            foreach (var model in models ?? [])
            {
                unitOfWork.SetModel(model, isFirst[model.Side]);
            }

            unitOfWork.AddPoints(points);
            return training;
        });
        waitingPoints.Clear();
        return saved;
    });

    /// <summary>The one place that tells the ends without a result apart. By now games and trainer have ended.</summary>
    private async Task<QueueRunEnd> EndByExceptionAsync(Exception exception)
    {
        if (FindRequestedEnd(exception) is { } requested)
        {
            return requested;
        }

        var reason = exception switch
        {
            TrainerNotAvailableException => TrainingFailureReason.TrainerNotAvailable,
            TrainerFailedException or ModelUnreadableException => TrainingFailureReason.TrainerFailed,
            _ => TrainingFailureReason.EngineFailed,
        };
        var trainerText = (exception as TrainerFailedException)?.Text;

        // The logger takes the TraceId from the same place.
        var traceId = Activity.Current?.TraceId.ToHexString();
        var now = timeProvider.GetUtcNow();
        try
        {
            var failed = await SaveAsync(training => training.Fail(reason, now, traceId, trainerText));
            logger.Failed(failed, exception);
            return new QueueRunEnd(IsStillRunning: false);
        }
        catch (Exception notSaved)
        {
            logger.FailureNotSaved(exception, Id, reason);
            return FindRequestedEnd(notSaved)

                // Whatever the reason is: only the recovery can bring a training without a run out of its state.
                ?? throw new DatabaseLostException(
                    $"the failure of training {Id} could not be saved ({notSaved.GetType().Name})");
        }
    }

    /// <summary>Null when the run has failed by itself.</summary>
    /// <exception cref="DatabaseLostException">The run or somebody else has lost the database.</exception>
    private QueueRunEnd? FindRequestedEnd(Exception exception)
    {
        if (exception is DatabaseLostException lost)
        {
            throw new DatabaseLostException(lost.Reason);
        }

        lock (gate)
        {
            if (lostReason is not null)
            {
                throw new DatabaseLostException(lostReason);
            }

            return ending ? new QueueRunEnd(IsStillRunning: true) : null;
        }
    }

    /// <summary>Not awaited by the run: a callback could take long.</summary>
    private async Task DisposeAfterCancellationAsync(Task pending)
    {
        await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Dispose();
    }
}
