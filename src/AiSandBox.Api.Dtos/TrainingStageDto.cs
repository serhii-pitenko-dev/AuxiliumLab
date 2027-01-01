namespace AiSandBox.Api.Dtos;

/// <summary>A stage with its settings and its progress, as it was saved last.</summary>
public sealed record TrainingStageDto
{
    /// <summary>From 1.</summary>
    public required int Number { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>The number of the settings: the stage ends with the rollout that reaches it.</summary>
    public required int EpisodesToPlay { get; init; }

    public required int MaxTurns { get; init; }

    /// <summary>Never in a training without enemies.</summary>
    public required bool WithEnemies { get; init; }

    /// <summary>
    /// The number that counts: the one given for this stage, otherwise the one that follows from the setting for a map of this
    /// size. 0 without enemies.
    /// </summary>
    public required int EnemyCount { get; init; }

    /// <summary><see cref="EnemyCount"/> was given for this stage and does not follow from the setting.</summary>
    public required bool IsEnemyCountTyped { get; init; }

    /// <summary>The success in whole percent that marks the stage as Reached. Null when both sides learn.</summary>
    public required int? ThresholdPercent { get; init; }

    /// <summary>How many games run at the same time.</summary>
    public required int Games { get; init; }

    /// <summary>The steps of every game in a rollout. Null in a training with enemies.</summary>
    public required int? StepsPerGame { get; init; }

    /// <summary>
    /// Waiting, Running, Reached or NotReached, and Finished instead of the last two when both sides learn. The stage in which a
    /// training has failed stays Running.
    /// </summary>
    public required string State { get; init; }

    /// <summary>Ended ones. Can be more than <see cref="EpisodesToPlay"/>.</summary>
    public required long Episodes { get; init; }

    /// <summary>The share of won ones among the latest episodes, 0 to 1, not rounded. Null when none has ended.</summary>
    public required double? FoundExitRate { get; init; }

    /// <summary>The share of those in which the hero was caught, like <see cref="FoundExitRate"/>.</summary>
    public required double? CaughtRate { get; init; }

    /// <summary>The share of those that the turn limit has ended, like <see cref="FoundExitRate"/>.</summary>
    public required double? TurnLimitRate { get; init; }

    /// <summary>
    /// Blocked steps / all steps of the hero in the same episodes. Null, like the two below, when it was not counted: the stage has
    /// not played yet, or did before this was counted.
    /// </summary>
    public required CountedShareDto? BlockedSteps { get; init; }

    /// <summary>
    /// Episodes that the hero ended by entering the cell of an enemy that it saw before / all caught ones among these episodes.
    /// </summary>
    public required CountedShareDto? WalkedIntoEnemy { get; init; }

    /// <summary>Steps of enemies that another enemy has blocked / all steps of enemies in these episodes.</summary>
    public required CountedShareDto? EnemiesInEachOthersWay { get; init; }

    /// <summary>
    /// In how many of all ended <see cref="Episodes"/> the map had fewer enemies than <see cref="EnemyCount"/>, because it had no
    /// room for more. Null in a stage without enemies, and when it was not counted: the stage is older than this figure.
    /// </summary>
    public required long? GamesWithFewerEnemies { get; init; }

    /// <summary>Of the won ones among these episodes. Null when none was won.</summary>
    public required double? AverageWonSteps { get; init; }

    public required long RunningSeconds { get; init; }

    /// <summary>The exact running time / <see cref="Episodes"/>, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }
}
