namespace AiSandBox.Simulation.Contracts;

public sealed record TrainingStageProgress
{
    /// <summary>From 1.</summary>
    public required int Number { get; init; }

    public required TrainingStageSettings Settings { get; init; }

    /// <summary>How many games run at the same time.</summary>
    public required int Games { get; init; }

    /// <summary>
    /// The steps of every game in a rollout. Null in a training with enemies: there a side learns from
    /// <see cref="RolloutRules.DecisionsWithEnemies"/> decisions.
    /// </summary>
    public required int? StepsPerGame { get; init; }

    public required TrainingStageState State { get; init; }

    /// <summary>Ended ones. Can be more than those of the settings.</summary>
    public required long Episodes { get; init; }

    /// <summary>
    /// Found exits / all of the last <see cref="TrainingLimits.LatestEpisodes"/> episodes, not rounded. Null when none has ended.
    /// </summary>
    public required double? FoundExitRate { get; init; }

    /// <summary>Those among these episodes in which the hero was caught, like <see cref="FoundExitRate"/>.</summary>
    public required double? CaughtRate { get; init; }

    /// <summary>Those among these episodes that the turn limit has ended, like <see cref="FoundExitRate"/>.</summary>
    public required double? TurnLimitRate { get; init; }

    /// <summary>
    /// Blocked steps / all steps of the hero in the same episodes. Null, like the two below, when it was not counted: before the
    /// stage has played, and when it was played before feature 0021.
    /// </summary>
    public required CountedShare? BlockedSteps { get; init; }

    /// <summary>Those that ended by <see cref="EpisodeResult.WalkedIntoEnemy"/> / all caught ones among these episodes.</summary>
    public required CountedShare? WalkedIntoEnemy { get; init; }

    /// <summary>Steps of enemies that another enemy has blocked / all steps of enemies in these episodes.</summary>
    public required CountedShare? EnemiesInEachOthersWay { get; init; }

    /// <summary>
    /// In how many of all ended <see cref="Episodes"/> the first state had fewer enemies than were set: a crowded map has no room
    /// for all. Null in a stage without enemies, and when it was not counted because the stage is older than feature 0023.
    /// </summary>
    public required long? GamesWithFewerEnemies { get; init; }

    /// <summary>Of the won ones among these episodes. Null when none was won.</summary>
    public required double? AverageWonSteps { get; init; }

    public required long RunningSeconds { get; init; }

    /// <summary>The exact running time / <see cref="Episodes"/>, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }
}
