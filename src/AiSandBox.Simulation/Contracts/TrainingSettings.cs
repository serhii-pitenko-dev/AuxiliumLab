namespace AiSandBox.Simulation.Contracts;

/// <summary>What all stages of a training have in common. The limits are <see cref="TrainingLimits"/>.</summary>
public sealed record TrainingSettings
{
    /// <summary>The side of the largest map: 10 to 100, in steps of 10. There is a stage for every side up to it.</summary>
    public int LargestMap { get; init; } = 30;

    /// <summary>Whole percent, see <see cref="MapSettings.BlockSharePercent"/>.</summary>
    public int BlockSharePercent { get; init; } = 20;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>In cells, 1 to 10. The model can play only with this one.</summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    /// <summary>For the step that reaches the exit: 0.1 to 100, at most 2 decimals.</summary>
    public decimal ExitReward { get; init; } = 1;

    /// <summary>For a whole episode without the exit: -100 to 0, at most 2 decimals.</summary>
    public decimal Penalty { get; init; } = -1;

    /// <summary>The share of found exits that a stage must have, in whole percent, 1 to 100.</summary>
    public int ThresholdPercent { get; init; } = 80;
}
