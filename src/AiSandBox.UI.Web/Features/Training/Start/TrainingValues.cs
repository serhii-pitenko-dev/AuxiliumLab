using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// The values of a training that can be others in every variant of an experiment, as they stand in the fields: also empty or wrong
/// ones, and those that have no meaning in this training. What they mean together is a question for
/// <see cref="TrainingConditions"/>.
/// </summary>
internal sealed record TrainingValues
{
    /// <summary>Only when the sides learn in turns.</summary>
    public int? LearningsPerPhase { get; init; }

    public int? BlockSharePercent { get; init; }

    /// <summary>Of the hero.</summary>
    public int? ActorSpeed { get; init; }

    /// <summary>What the user has given. It is not lost while that of the model counts.</summary>
    public int? OwnVisionRadius { get; init; }

    /// <summary>Of the model in <see cref="Brain"/>.</summary>
    public int? ModelVisionRadius { get; init; }

    /// <summary>Only when the hero does not learn.</summary>
    public required BrainChoice Brain { get; init; }

    /// <summary>What it means is the same in all variants, so it is not here.</summary>
    public decimal? EnemyValue { get; init; }

    public int? EnemyDistance { get; init; }

    public int? EnemySpeed { get; init; }

    /// <inheritdoc cref="OwnVisionRadius"/>
    public int? OwnEnemyVisionRadius { get; init; }

    /// <summary>Of the model in <see cref="EnemyBrain"/>.</summary>
    public int? ModelEnemyVisionRadius { get; init; }

    /// <summary>Only when the enemies do not learn.</summary>
    public required BrainChoice EnemyBrain { get; init; }

    /// <summary>For the hero, as the three below.</summary>
    public decimal? ExitReward { get; init; }

    public decimal? CaughtPenalty { get; init; }

    public decimal? Penalty { get; init; }

    /// <summary>For every single hit into a wall.</summary>
    public decimal? WallPenalty { get; init; }

    /// <summary>For the enemies, as the four below.</summary>
    public decimal? CatchReward { get; init; }

    public decimal? CatchBonus { get; init; }

    public decimal? ExitPenalty { get; init; }

    public decimal? EnemyPenalty { get; init; }

    /// <inheritdoc cref="WallPenalty"/>
    public decimal? EnemyWallPenalty { get; init; }

    /// <summary>The user has given a threshold, perhaps an empty one. Otherwise the default counts.</summary>
    public bool HasOwnThreshold { get; init; }

    public int? OwnThresholdPercent { get; init; }

    /// <summary>The defaults, also of the settings that have no meaning yet: they are there when the mode is changed.</summary>
    public static TrainingValues GetDefaults(OptionsDto options)
    {
        var training = options.Training;
        return new TrainingValues
        {
            LearningsPerPhase = GetFirst(defaults => defaults.LearningsPerPhase),
            BlockSharePercent = training.BlockSharePercent.Default,
            ActorSpeed = training.ActorSpeed.Default,
            OwnVisionRadius = training.VisionRadius.Default,
            Brain = new BrainChoice(GetFirst(defaults => defaults.Brain)),
            EnemyValue = options.Enemies.Value.Default,
            EnemyDistance = options.Enemies.Distance.Default,
            EnemySpeed = options.Enemies.Speed.Default,
            OwnEnemyVisionRadius = options.Enemies.VisionRadius.Default,
            EnemyBrain = new BrainChoice(GetFirst(defaults => defaults.EnemyBrain)),
            ExitReward = GetFirst(defaults => defaults.ExitReward),
            CaughtPenalty = GetFirst(defaults => defaults.CaughtPenalty),
            Penalty = GetFirst(defaults => defaults.Penalty),
            WallPenalty = GetFirst(defaults => defaults.WallPenalty),
            CatchReward = GetFirst(defaults => defaults.EnemyRewards?.CatchReward),
            CatchBonus = GetFirst(defaults => defaults.EnemyRewards?.CatchBonus),
            ExitPenalty = GetFirst(defaults => defaults.EnemyRewards?.ExitPenalty),
            EnemyPenalty = GetFirst(defaults => defaults.EnemyRewards?.Penalty),
            EnemyWallPenalty = GetFirst(defaults => defaults.EnemyRewards?.WallPenalty),
        };

        // The first default of a setting that not every training has.
        T? GetFirst<T>(Func<TrainingDefaultsDto, T?> get) => training.Modes
            .SelectMany(mode => new[] { mode.WithoutEnemies, mode.WithEnemies })
            .OfType<TrainingDefaultsDto>()
            .Select(get)
            .FirstOrDefault(value => value is not null);
    }
}
