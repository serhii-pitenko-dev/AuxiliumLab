using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// A side that learns in stages, each on maps of one size, and its model. Has the results of the stages and every change of
/// <see cref="TrainingState"/>. A wrong call of the program is an <see cref="InvalidOperationException"/>.
/// </summary>
internal sealed class Training
{
    /// <summary>So many stages one after another that have not reached the threshold end the training.</summary>
    private const int MaxStagesBelowThreshold = 2;

    private readonly List<TrainingStage> stages = [];

    /// <summary>For EF Core.</summary>
    private Training()
    {
    }

    /// <summary>Also the id of its models, one per side that learns. Taken from the database before the training is saved, because the name has it.</summary>
    public long Id { get; private set; }

    /// <summary>
    /// Raised with every change. Whoever saves finds out by it that somebody else has saved in the meantime; so nothing is saved
    /// late for a training that has ended or was deleted.
    /// </summary>
    public long Revision { get; private set; }

    /// <summary>Unique. Null when the start had none.</summary>
    public string? RequestKey { get; private set; }

    /// <summary>Set only when the training is created. Null when it was started alone.</summary>
    public long? ExperimentId { get; private set; }

    /// <summary>The number in the experiment, from 1. It never changes. Null exactly when <see cref="ExperimentId"/> is.</summary>
    public int? Variant { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Unique. Equal for names that differ only in case.</summary>
    public string NormalizedName { get; private set; } = null!;

    public TrainingSettings Settings { get; private set; } = null!;

    public long Seed { get; private set; }

    public TrainingState State { get; private set; }

    /// <summary>In one sequence with those of the series. The queued one with the lowest number is the next one.</summary>
    public long QueuePosition { get; private set; }

    /// <summary>In their order.</summary>
    public IReadOnlyList<TrainingStage> Stages => stages;

    /// <summary>Null until the trainer has taken the training.</summary>
    public TrainerStarted? Trainer { get; private set; }

    public DateTimeOffset Created { get; private set; }

    public DateTimeOffset? Started { get; private set; }

    public DateTimeOffset? Ended { get; private set; }

    /// <summary>Completed before or with the last stage, because two stages one after another were below the threshold.</summary>
    public bool ThresholdNotReached { get; private set; }

    public TrainingFailure? Failure { get; private set; }

    /// <summary>Null before the first stage and after the end, unless the training has failed in it.</summary>
    public TrainingStage? RunningStage => stages.Find(stage => stage.State == TrainingStageState.Running);

    /// <summary>
    /// How often the hero has learned until the last save. Null when it does not learn, and in trainings of before feature 0014,
    /// which did not count.
    /// </summary>
    public int? HeroLearnings { get; private set; }

    /// <summary>As <see cref="HeroLearnings"/>, all enemies together.</summary>
    public int? EnemyLearnings { get; private set; }

    /// <summary>
    /// The number of the stage whose model of the hero is saved. Null when there is none: the hero does not learn, or it had not
    /// learned yet when the last finished stage ended.
    /// </summary>
    public int? HeroModelStage { get; private set; }

    /// <summary>As <see cref="HeroModelStage"/>.</summary>
    public int? EnemyModelStage { get; private set; }

    /// <summary>The last name of the model of the opponent. Null as long as that exists, and without one.</summary>
    public string? DeletedOpponentName { get; private set; }

    /// <summary>It will not play any more.</summary>
    public bool HasEnded => State is TrainingState.Completed or TrainingState.Failed;

    /// <summary>A new training, queued.</summary>
    /// <param name="queuePosition">Behind all series and trainings.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting, a stage, the number of stages, the name or the length of the request key is not valid.
    /// </exception>
    public static Training Create(long id, StartTrainingCommand command, long queuePosition, DateTimeOffset now)
    {
        var (settings, stageSettings) = TrainingSettingsValidator.Check(command);
        if (command.RequestKey is { } requestKey)
        {
            EpisodeSetupValidator.CheckLimits(
                nameof(StartTrainingCommand.RequestKey),
                requestKey.Length,
                TrainingLimits.MinRequestKeyLength,
                TrainingLimits.MaxRequestKeyLength);
        }

        var training = new Training
        {
            Id = id,
            RequestKey = command.RequestKey,
            Settings = settings,
            Seed = command.Seed,
            State = TrainingState.Queued,
            QueuePosition = queuePosition,
            Created = now,
            HeroLearnings = settings.Learns.Learns(ActorSide.Hero) ? 0 : null,
            EnemyLearnings = settings.Learns.Learns(ActorSide.Enemy) ? 0 : null,
        };
        training.SetName(command.Name ?? TrainingName.Create(settings, stageSettings, id));
        training.stages.AddRange(stageSettings.Select((stage, index) => new TrainingStage(
            id,
            index + 1,
            stage,
            settings.HasEnemies
                ? RolloutSize.WithEnemies
                : RolloutSize.Calculate(stage.MaxTurns * settings.ActorSpeed))));
        return training;
    }

    /// <summary>The training of a variant of an experiment, queued. Otherwise it is as every other one.</summary>
    /// <param name="id">Of the training.</param>
    /// <param name="experiment">Saved together with it.</param>
    /// <param name="variant">From 1.</param>
    /// <param name="settings">Of the variant, with the vision radius of its model.</param>
    /// <param name="stages">Of all variants.</param>
    /// <param name="seed">Of all variants.</param>
    /// <param name="queuePosition">Behind the variant before, and behind everything else.</param>
    /// <param name="now">The time of the start.</param>
    /// <exception cref="InvalidEpisodeSetupException">A setting or a stage is not valid.</exception>
    public static Training CreateVariant(
        long id,
        Experiment experiment,
        int variant,
        TrainingSettings settings,
        IReadOnlyList<TrainingStageSettings> stages,
        long seed,
        long queuePosition,
        DateTimeOffset now)
    {
        var training = Create(
            id,
            new StartTrainingCommand(settings, seed, stages, experiment.GetNameOfVariant(variant)),
            queuePosition,
            now);
        training.ExperimentId = experiment.Id;
        training.Variant = variant;
        return training;
    }

    public int? GetLearnings(ActorSide side) => side == ActorSide.Hero ? HeroLearnings : EnemyLearnings;

    public int? GetModelStage(ActorSide side) => side == ActorSide.Hero ? HeroModelStage : EnemyModelStage;

    /// <summary>
    /// The vision radius of the model of a side. Null when there is none that can be chosen: before the end of the training, and
    /// when the side has never learned.
    /// </summary>
    public int? GetModelRadius(ActorSide side) =>
        HasEnded && GetModelStage(side) is not null ? Settings.GetVisionRadius(side) : null;

    /// <exception cref="InvalidEpisodeSetupException">The name is not valid.</exception>
    public void Rename(string name)
    {
        SetName(name);
        Revision++;
    }

    /// <summary>It is the turn of the training. Its first stage starts when the trainer has taken it.</summary>
    public void Start(DateTimeOffset now)
    {
        Require(TrainingState.Queued);
        State = TrainingState.Running;
        Started = now;
        Revision++;
    }

    /// <summary>The trainer has taken the training; the first stage starts.</summary>
    public void StartFirstStage(TrainerStarted trainer)
    {
        Require(TrainingState.Running);
        Trainer = trainer;
        stages[0].Start();
        Revision++;
    }

    /// <param name="counts">Of the whole running stage.</param>
    /// <param name="elapsed">The running time since the last call for this stage.</param>
    public void SetProgress(StageCounts counts, TimeSpan elapsed)
    {
        RequireRunningStage().SetProgress(counts, elapsed);
        Revision++;
    }

    /// <param name="learnings">Of every side that learns, since the start of the training.</param>
    public void SetLearnings(IReadOnlyDictionary<ActorSide, int> learnings)
    {
        Require(TrainingState.Running);
        HeroLearnings = Get(ActorSide.Hero);
        EnemyLearnings = Get(ActorSide.Enemy);
        Revision++;

        int? Get(ActorSide side) => Settings.Learns.Learns(side) ? learnings[side] : null;
    }

    /// <summary>
    /// Ends the running stage, whose progress and learnings were set. Then the next one starts, or the training is completed. The
    /// models of the sides that have learned are saved together with it.
    /// </summary>
    public void FinishStage(DateTimeOffset now)
    {
        var stage = RequireRunningStage();
        stage.Finish(Settings.Learns.GetSides()[0], Settings.GetThreshold(stage.Settings));
        HeroModelStage = HeroLearnings > 0 ? stage.Number : HeroModelStage;
        EnemyModelStage = EnemyLearnings > 0 ? stage.Number : EnemyModelStage;
        Revision++;

        // In a training with enemies a stage without them is as if it were not there.
        var last = stages.Take(stage.Number)
            .Where(item => !Settings.HasEnemies || item.Settings.WithEnemies)
            .TakeLast(MaxStagesBelowThreshold)
            .ToList();
        ThresholdNotReached = last.Count == MaxStagesBelowThreshold
            && last.TrueForAll(item => item.State == TrainingStageState.NotReached);
        if (ThresholdNotReached || stage.Number == stages.Count)
        {
            State = TrainingState.Completed;
            Ended = now;
        }
        else
        {
            stages[stage.Number].Start();
        }
    }

    /// <summary>Everything that was saved stays, also the stage in which it failed.</summary>
    /// <param name="traceId">Of the line in the log, null when there is none.</param>
    /// <param name="trainerText">As the trainer has sent it. Null when it has reported nothing.</param>
    public void Fail(TrainingFailureReason reason, DateTimeOffset now, string? traceId = null, string? trainerText = null)
    {
        Require(TrainingState.Running);
        var stage = RunningStage;
        State = TrainingState.Failed;
        Ended = now;
        Failure = new TrainingFailure(
            reason, now, stage?.Number, stage?.Episodes, traceId, trainerText is null ? null : GetEnd(trainerText));
        Revision++;
    }

    /// <summary>The model that its opponent has played with is deleted. The training keeps the id and the last name.</summary>
    public void KeepOpponentName(string name)
    {
        if (!HasEnded || (Settings.ModelId ?? Settings.Enemies.ModelId) is null)
        {
            throw new InvalidOperationException($"The model of the opponent in training {Id} cannot be deleted.");
        }

        DeletedOpponentName = name;
        Revision++;
    }

    /// <summary>The end of the text says what has happened. PostgreSQL has no text with the character 0.</summary>
    private static string GetEnd(string text)
    {
        text = text.Replace("\0", string.Empty, StringComparison.Ordinal);
        var start = Math.Max(0, text.Length - TrainingLimits.MaxTrainerTextLength);

        // The second half of a character outside of the first 65,536 is no text of its own.
        return text[(start > 0 && char.IsLowSurrogate(text[start]) ? start + 1 : start)..];
    }

    private void SetName(string name)
    {
        UserGivenName.Check(
            name, nameof(Name), "training", TrainingLimits.MinNameLength, TrainingLimits.MaxNameLength);
        Name = name;
        NormalizedName = UserGivenName.Normalize(name);
    }

    private TrainingStage RequireRunningStage()
    {
        Require(TrainingState.Running);
        return RunningStage ?? throw new InvalidOperationException($"No stage of training {Id} is running.");
    }

    private void Require(TrainingState state)
    {
        if (State != state)
        {
            throw new InvalidOperationException($"Training {Id} is {State}, but must be {state}.");
        }
    }
}
