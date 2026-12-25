using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// One model that learns in stages, each on maps of one size. Has the results of the stages and every change of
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

    /// <summary>Also the id of its model. Taken from the database before the training is saved, because the name has it.</summary>
    public long Id { get; private set; }

    /// <summary>
    /// Raised with every change. Whoever saves finds out by it that somebody else has saved in the meantime; so nothing is saved
    /// late for a training that has ended or was deleted.
    /// </summary>
    public long Revision { get; private set; }

    /// <summary>Unique. Null when the start had none.</summary>
    public string? RequestKey { get; private set; }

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

    /// <summary>The vision radius of its model. Null while the training has no model that can be chosen.</summary>
    public int? ModelRadius =>
        State is TrainingState.Completed or TrainingState.Failed
        && stages.Exists(stage => stage.State is TrainingStageState.Reached or TrainingStageState.NotReached)
            ? Settings.VisionRadius
            : null;

    /// <summary>A new training, queued.</summary>
    /// <param name="queuePosition">Behind all series and trainings.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting, a stage, the number of stages, the name or the length of the request key is not valid.
    /// </exception>
    public static Training Create(long id, StartTrainingCommand command, long queuePosition, DateTimeOffset now)
    {
        var settings = command.Settings;
        TrainingSettingsValidator.CheckCommon(settings);

        // The proposal needs a valid speed.
        var stageSettings = command.Stages ?? ProposedStages.Create(
            TrainingLimits.DefaultWidth, TrainingLimits.DefaultHeight, settings.ActorSpeed);
        TrainingSettingsValidator.CheckStages(settings, stageSettings);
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
        };
        training.SetName(command.Name ?? CreateDefaultName(settings, stageSettings, id));
        training.stages.AddRange(stageSettings.Select((stage, index) => new TrainingStage(
            id, index + 1, stage, RolloutSize.Calculate(stage.MaxTurns * settings.ActorSpeed))));
        return training;
    }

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

    /// <summary>
    /// Ends the running stage, whose progress was set. Then the next one starts, or the training is completed. Its model is saved
    /// together with it.
    /// </summary>
    public void FinishStage(DateTimeOffset now)
    {
        var stage = RequireRunningStage();
        stage.Finish(Settings.ThresholdPercent);
        Revision++;

        var last = stages.Take(stage.Number).TakeLast(MaxStagesBelowThreshold).ToList();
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

    private static string CreateDefaultName(
        TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages, long id)
    {
        var largest = GetLargest(stages);
        return FormattableString.Invariant(
            $"PPO {largest.Width}x{largest.Height} b{settings.BlockSharePercent} r{settings.VisionRadius} #{id}");
    }

    /// <summary>The largest stage: the one with the most cells, the first of several.</summary>
    private static TrainingStageSettings GetLargest(IReadOnlyList<TrainingStageSettings> stages) =>
        stages.OrderByDescending(stage => stage.Width * stage.Height).First();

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
