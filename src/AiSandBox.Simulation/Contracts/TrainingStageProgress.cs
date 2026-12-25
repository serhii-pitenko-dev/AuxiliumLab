namespace AiSandBox.Simulation.Contracts;

public sealed record TrainingStageProgress
{
    /// <summary>From 1.</summary>
    public required int Number { get; init; }

    public required TrainingStageSettings Settings { get; init; }

    /// <summary>How many games run at the same time.</summary>
    public required int Games { get; init; }

    /// <summary>The steps of every game in a rollout.</summary>
    public required int StepsPerGame { get; init; }

    public required TrainingStageState State { get; init; }

    /// <summary>Ended ones. Can be more than those of the settings.</summary>
    public required long Episodes { get; init; }

    /// <summary>
    /// Won / all of the last <see cref="TrainingLimits.LatestEpisodes"/> episodes, not rounded. Null when none has ended.
    /// </summary>
    public required double? FoundExitRate { get; init; }

    /// <summary>Of the won ones among these episodes. Null when none was won.</summary>
    public required double? AverageWonSteps { get; init; }

    public required long RunningSeconds { get; init; }
}
