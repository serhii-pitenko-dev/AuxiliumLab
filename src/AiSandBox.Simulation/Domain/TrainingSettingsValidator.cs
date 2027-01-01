using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Simulation.Contracts.TrainingLimits;

namespace AiSandBox.Simulation.Domain;

/// <summary>Checks <see cref="TrainingLimits"/> and which settings a training has.</summary>
internal static class TrainingSettingsValidator
{
    /// <summary>
    /// Checks a new training and returns what is saved of it: its settings, and its stages or the proposed ones. Only for new work:
    /// what was saved before plays on with the rules of its time.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">A setting, a stage or the number of stages is not valid.</exception>
    public static (TrainingSettings Settings, IReadOnlyList<TrainingStageSettings> Stages) Check(StartTrainingCommand command)
    {
        CheckCommon(command.Settings);
        var settings = ToSaved(command.Settings);

        // The proposal needs valid settings.
        var stages = command.Stages
            ?? ProposedStages.Create(TrainingLimits.DefaultWidth, TrainingLimits.DefaultHeight, settings);
        CheckStages(settings, stages);
        return (settings, stages);
    }

    /// <summary>What all stages have in common.</summary>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting is outside its limits, missing, or given although it has no meaning in this training.
    /// </exception>
    public static void CheckCommon(TrainingSettings settings)
    {
        if (!LearningModes.All.Contains(settings.Learns))
        {
            throw Invalid(
                nameof(TrainingSettings.Learns),
                $"is {settings.Learns}, but must be one of: {string.Join(", ", LearningModes.All)}");
        }

        var defaults = TrainingSettings.GetDefaults(settings.Learns, settings.HasEnemies);
        CheckIsGiven(nameof(TrainingSettings.LearningsPerPhase), settings.LearningsPerPhase, defaults.LearningsPerPhase);
        if (settings.LearningsPerPhase is { } learnings)
        {
            CheckLimits(
                nameof(TrainingSettings.LearningsPerPhase), learnings, MinLearningsPerPhase, MaxLearningsPerPhase);
        }

        CheckLimits(
            nameof(TrainingSettings.BlockSharePercent),
            settings.BlockSharePercent,
            EpisodeLimits.MinBlockSharePercent,
            EpisodeLimits.MaxBlockSharePercent);
        CheckLimits(
            nameof(TrainingSettings.ActorSpeed),
            settings.ActorSpeed,
            EpisodeLimits.MinActorSpeed,
            EpisodeLimits.MaxActorSpeed);
        CheckEnemies(settings);
        CheckVisionRadius(settings, ActorSide.Hero, nameof(TrainingSettings.VisionRadius));
        CheckVisionRadius(settings, ActorSide.Enemy, GetPathOfEnemies(nameof(TrainingEnemySettings.VisionRadius)));

        CheckIsGiven(nameof(TrainingSettings.ActorBrain), settings.ActorBrain, defaults.ActorBrain);
        CheckBrain(ActorSide.Hero, nameof(TrainingSettings.ActorBrain), settings.ActorBrain, settings.ModelId);

        // Without enemies their brain has no effect, but is no error, as in the other settings of episodes.
        if (settings.HasEnemies)
        {
            CheckIsGiven(
                GetPathOfEnemies(nameof(TrainingEnemySettings.Brain)), settings.Enemies.Brain, defaults.Enemies.Brain);
        }

        CheckBrain(
            ActorSide.Enemy,
            GetPathOfEnemies(nameof(TrainingEnemySettings.Brain)),
            settings.Enemies.Brain,
            settings.Enemies.ModelId);

        CheckIsGiven(nameof(TrainingSettings.ExitReward), settings.ExitReward, defaults.ExitReward);
        CheckReward(nameof(TrainingSettings.ExitReward), settings.ExitReward, MinExitReward, MaxExitReward);
        CheckIsGiven(nameof(TrainingSettings.CaughtPenalty), settings.CaughtPenalty, defaults.CaughtPenalty);
        CheckReward(nameof(TrainingSettings.CaughtPenalty), settings.CaughtPenalty, MinPenalty, MaxPenalty);
        CheckIsGiven(nameof(TrainingSettings.Penalty), settings.Penalty, defaults.Penalty);
        CheckReward(nameof(TrainingSettings.Penalty), settings.Penalty, MinPenalty, MaxPenalty);
        CheckIsGiven(nameof(TrainingSettings.WallPenalty), settings.WallPenalty, defaults.WallPenalty);
        CheckReward(
            nameof(TrainingSettings.WallPenalty), settings.WallPenalty, MinWallPenalty, MaxPenalty, MaxWallPenaltyDecimals);
        CheckIsGiven(nameof(TrainingSettings.EnemyRewards), settings.EnemyRewards, defaults.EnemyRewards);
        if (settings.EnemyRewards is { } rewards)
        {
            CheckReward(GetPathOfRewards(nameof(rewards.CatchReward)), rewards.CatchReward, MinExitReward, MaxExitReward);
            CheckReward(GetPathOfRewards(nameof(rewards.CatchBonus)), rewards.CatchBonus, MinCatchBonus, MaxCatchBonus);
            CheckReward(GetPathOfRewards(nameof(rewards.ExitPenalty)), rewards.ExitPenalty, MinPenalty, MaxPenalty);
            CheckReward(GetPathOfRewards(nameof(rewards.Penalty)), rewards.Penalty, MinPenalty, MaxPenalty);
            CheckReward(
                GetPathOfRewards(nameof(rewards.WallPenalty)),
                rewards.WallPenalty,
                MinWallPenalty,
                MaxPenalty,
                MaxWallPenaltyDecimals);
        }

        CheckIsGiven(nameof(TrainingSettings.ThresholdPercent), settings.ThresholdPercent, defaults.ThresholdPercent);
        if (settings.ThresholdPercent is { } threshold)
        {
            CheckLimits(nameof(TrainingSettings.ThresholdPercent), threshold, MinThresholdPercent, MaxThresholdPercent);
        }
    }

    /// <summary>
    /// What is saved: without enemies their other settings have no effect and get their defaults. How the number was set stays.
    /// </summary>
    /// <param name="settings">Valid ones.</param>
    public static TrainingSettings ToSaved(TrainingSettings settings) =>
        settings.HasEnemies
            ? settings
            : settings with { Enemies = new TrainingEnemySettings { Amount = settings.Enemies.Amount } };

    /// <param name="settings">Valid ones.</param>
    /// <param name="stages">In their order.</param>
    /// <exception cref="InvalidEpisodeSetupException">The number of stages or one of them is not valid.</exception>
    public static void CheckStages(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        if (stages.Count is < MinStages or > MaxStages)
        {
            throw Invalid(
                nameof(StartTrainingCommand.Stages),
                $"has {stages.Count} stages, but must have from {MinStages} to {MaxStages}");
        }

        for (var index = 0; index < stages.Count; index++)
        {
            var stage = stages[index];
            CheckLimits(GetPath(index, nameof(stage.Width)), stage.Width, MinWidth, MaxWidth);
            CheckLimits(GetPath(index, nameof(stage.Height)), stage.Height, MinHeight, MaxHeight);
            CheckLimits(GetPath(index, nameof(stage.Episodes)), stage.Episodes, MinEpisodes, MaxEpisodes);
            CheckLimits(GetPath(index, nameof(stage.MaxTurns)), stage.MaxTurns, MinTurns, MaxTurns);
            if (stage.EnemyCount is { } count)
            {
                CheckLimits(GetPath(index, nameof(stage.EnemyCount)), count, MinEnemyCount, MaxEnemyCount);
            }
        }

        // In this order: a distance that is too large leaves no room, and with too many enemies the turns are too many too.
        CheckMarks(settings, stages);
        CheckDistance(settings, stages);
        CheckNumbers(settings, stages);
        for (var index = 0; index < stages.Count; index++)
        {
            CheckLength(settings, stages[index], GetPath(index, nameof(TrainingStageSettings.MaxTurns)));
        }
    }

    private static void CheckEnemies(TrainingSettings settings)
    {
        EnemyRules.CheckAmount(settings.Enemies.Amount);
        if (!settings.HasEnemies && settings.Learns.NeedsEnemies())
        {
            throw Invalid(
                EnemyRules.GetSettingOfValue(settings.Enemies.Amount),
                $"is 0, but must be above 0 when {settings.Learns} learns");
        }

        CheckLimits(
            GetPathOfEnemies(nameof(TrainingEnemySettings.Distance)),
            settings.Enemies.Distance,
            EpisodeLimits.MinEnemyDistance,
            EpisodeLimits.MaxEnemyDistance);
        CheckLimits(
            GetPathOfEnemies(nameof(TrainingEnemySettings.Speed)),
            settings.Enemies.Speed,
            EpisodeLimits.MinActorSpeed,
            EpisodeLimits.MaxActorSpeed);
    }

    private static void CheckVisionRadius(TrainingSettings settings, ActorSide side, string setting)
    {
        var (min, max) = settings.Learns.Learns(side)
            ? (MinVisionRadius, MaxVisionRadius)
            : (EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius);
        CheckLimits(setting, settings.GetVisionRadius(side), min, max);
    }

    private static void CheckBrain(ActorSide side, string setting, BrainKind? brain, long? modelId)
    {
        if (brain is { } given)
        {
            EpisodeSetupValidator.CheckBrain(setting, given, side);
        }

        ModelChoice.Check(side, brain, modelId);
    }

    /// <summary>Which stages have enemies.</summary>
    private static void CheckMarks(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        var hasEnemies = settings.HasEnemies;
        for (var index = 0; index < stages.Count; index++)
        {
            var setting = GetPath(index, nameof(TrainingStageSettings.WithEnemies));
            if (stages[index].WithEnemies && !hasEnemies)
            {
                throw Invalid(setting, "is true, but the training has no enemies");
            }

            if (!stages[index].WithEnemies && settings.Learns.NeedsEnemies())
            {
                throw Invalid(setting, "is false, but only a training of the hero can have stages without enemies");
            }

            if (!stages[index].WithEnemies && stages[index].EnemyCount is not null)
            {
                throw Invalid(
                    GetPath(index, nameof(TrainingStageSettings.EnemyCount)), "is given, but the stage has no enemies");
            }
        }

        if (hasEnemies && !stages.Any(stage => stage.WithEnemies))
        {
            throw Invalid(nameof(StartTrainingCommand.Stages), "has no stage with enemies, but the training has enemies");
        }
    }

    /// <summary>The error names the narrowest stage: a distance that is possible there is possible in every stage.</summary>
    private static void CheckDistance(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        var distance = settings.Enemies.Distance;
        var narrowest = Enumerable.Range(0, stages.Count)
            .Where(index => stages[index].WithEnemies && distance >= stages[index].Width)
            .OrderBy(index => stages[index].Width)
            .Take(1);
        foreach (var index in narrowest)
        {
            throw Invalid(
                GetPathOfEnemies(nameof(TrainingEnemySettings.Distance)),
                $"is {distance}, but must be smaller than the width of every stage with enemies, and stage {index + 1} has "
                + $"{stages[index].Width}: set a smaller distance, a wider stage, or a stage without enemies");
        }
    }

    /// <summary>
    /// Whether every stage with enemies has room for its number. Where the number follows from the setting of the training, the
    /// error names the stage with the smallest possible value: that one is possible in every stage.
    /// </summary>
    private static void CheckNumbers(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        var calculated = new List<(int Index, MapSettings Map)>();
        for (var index = 0; index < stages.Count; index++)
        {
            var (stage, map) = (stages[index], settings.GetMap(stages[index]));
            if (stage.EnemyCount is { } given)
            {
                EnemyRules.CheckNumber(
                    EnemyAmount.Fixed(given),
                    map,
                    GetNameOfMap(index),
                    GetPath(index, nameof(TrainingStageSettings.EnemyCount)));
            }
            else if (stage.WithEnemies)
            {
                calculated.Add((index, map));
            }
        }

        var amount = settings.Enemies.Amount;
        var smallest = calculated
            .OrderBy(stage => amount.GetLargestValue(stage.Map.Width, stage.Map.Height, EnemyRules.GetLimit(stage.Map)))
            .Take(1);
        foreach (var (index, map) in smallest)
        {
            EnemyRules.CheckNumber(amount, map, GetNameOfMap(index), EnemyRules.GetSettingOfValue(amount));
        }

        static string GetNameOfMap(int index) => $"a map of stage {index + 1}";
    }

    private static void CheckLength(TrainingSettings settings, TrainingStageSettings stage, string setting)
    {
        foreach (var side in settings.Learns.GetSides())
        {
            var steps = stage.MaxTurns * settings.GetSpeed(side);
            if (steps > MaxEpisodeSteps)
            {
                throw Invalid(setting, $"x the speed is {steps} steps, but at most {MaxEpisodeSteps} are possible");
            }
        }

        var allSteps = stage.MaxTurns * settings.GetStepsPerTurn(
            stage.Width, stage.Height, stage.WithEnemies, stage.EnemyCount);
        if (allSteps > EpisodeLimits.MaxEpisodeSteps)
        {
            throw Invalid(
                setting,
                $"is {stage.MaxTurns}, which gives {allSteps} steps of all actors, but at most "
                + $"{EpisodeLimits.MaxEpisodeSteps} are possible");
        }
    }

    private static string GetPath(int index, string setting) => $"{nameof(StartTrainingCommand.Stages)}[{index}].{setting}";

    private static string GetPathOfEnemies(string setting) => $"{nameof(TrainingSettings.Enemies)}.{setting}";

    private static string GetPathOfRewards(string setting) => $"{nameof(TrainingSettings.EnemyRewards)}.{setting}";

    /// <param name="needed">The default. Null: the setting has no meaning in this training.</param>
    private static void CheckIsGiven(string setting, object? value, object? needed)
    {
        if (value is null && needed is not null)
        {
            throw Invalid(setting, "is missing");
        }

        if (value is not null && needed is null)
        {
            throw Invalid(setting, "has no meaning in this training and must not be given");
        }
    }

    private static void CheckReward(
        string setting, decimal? given, decimal min, decimal max, int maxDecimals = MaxRewardDecimals)
    {
        if (given is not { } value)
        {
            return;
        }

        if (value < min || value > max)
        {
            throw Invalid(setting, FormattableString.Invariant($"is {value}, but must be from {min} to {max}"));
        }

        if (decimal.Round(value, maxDecimals) != value)
        {
            throw Invalid(
                setting, FormattableString.Invariant($"is {value}, but can have at most {maxDecimals} decimals"));
        }
    }

    private static void CheckLimits(string setting, int value, int min, int max) =>
        EpisodeSetupValidator.CheckLimits(setting, value, min, max);

    private static InvalidEpisodeSetupException Invalid(string setting, string problem) =>
        new(setting, $"{setting} {problem}.");
}
