namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The limits of the settings of a training, each value included. The block share and the speed have those of
/// <see cref="EpisodeLimits"/>.
/// </summary>
public static class TrainingLimits
{
    public const int MinStages = 1;
    public const int MaxStages = 10;

    /// <summary>
    /// Of the map of a stage, as the three below: the same as in every other episode. A proposal has a larger smallest size, see
    /// <see cref="ProposedStages.MinWidth"/>.
    /// </summary>
    public const int MinWidth = EpisodeLimits.MinWidth;

    public const int MaxWidth = EpisodeLimits.MaxWidth;
    public const int MinHeight = EpisodeLimits.MinHeight;
    public const int MaxHeight = EpisodeLimits.MaxHeight;

    /// <summary>The stages of a training without its own are those proposed for a map of this size.</summary>
    public const int DefaultWidth = 30;

    public const int DefaultHeight = 30;

    /// <summary>
    /// Of the number of enemies that a user gives a stage, if the map has room for it. A stage without enemies is one without its
    /// mark, so 0 is no number.
    /// </summary>
    public const int MinEnemyCount = 1;

    public const int MaxEnemyCount = EpisodeLimits.MaxEnemies;

    /// <summary>Of a side that learns. The input of the model has one size, so there is no radius for the whole map.</summary>
    public const int MinVisionRadius = 1;

    public const int MaxVisionRadius = 10;

    // Of the exit for the hero and of a catch for the enemies.
    public const decimal MinExitReward = 0.1m;
    public const decimal MaxExitReward = 100;
    // For the steps, for the hero that is caught, and for the enemies when it reaches the exit.
    public const decimal MinPenalty = -100;
    public const decimal MaxPenalty = 0;

    public const decimal MinCatchBonus = 0;
    public const decimal MaxCatchBonus = 100;

    /// <summary>Of all rewards and penalties, except for the price of a hit into a wall.</summary>
    public const int MaxRewardDecimals = 2;

    /// <summary>For one hit into a wall. The largest is <see cref="MaxPenalty"/>.</summary>
    public const decimal MinWallPenalty = -1;

    /// <summary>More than of the others, because it is for one step and not for an episode.</summary>
    public const int MaxWallPenaltyDecimals = 4;

    public const int MinThresholdPercent = 1;
    public const int MaxThresholdPercent = 100;

    /// <summary>When both sides learn in turns: the learnings of a side until the other one goes on.</summary>
    public const int MinLearningsPerPhase = 1;

    public const int MaxLearningsPerPhase = 100;

    /// <summary>Per stage.</summary>
    public const int MinEpisodes = 100;
    public const int MaxEpisodes = 1_000_000;

    /// <summary>Per stage.</summary>
    public const int MinTurns = EpisodeLimits.MinTurns;
    public const int MaxTurns = EpisodeLimits.MaxTurns;

    /// <summary>The most steps of a side that learns in the longest possible episode of a stage: turns x speed.</summary>
    public const int MaxEpisodeSteps = 20_000;

    public const int MinNameLength = 1;
    public const int MaxNameLength = 50;

    /// <summary>The length of <see cref="StartTrainingCommand.RequestKey"/>.</summary>
    public const int MinRequestKeyLength = 1;
    public const int MaxRequestKeyLength = 100;

    /// <summary>See <see cref="TrainingFailure.TrainerText"/>.</summary>
    public const int MaxTrainerTextLength = 4000;

    /// <summary>Success and average steps of a stage are those of its last episodes, at most this many.</summary>
    public const int LatestEpisodes = 1000;
}
