namespace AiSandBox.Simulation.Contracts;

/// <summary>What has happened in a training since the point before, in one stage. A point never changes.</summary>
public sealed record TrainingPointFigures
{
    /// <summary>From 1, without gaps over all stages.</summary>
    public required int Number { get; init; }

    /// <summary>The number of the stage.</summary>
    public required int Stage { get; init; }

    /// <summary>The running time of the training at the end of the point.</summary>
    public required long RunningMilliseconds { get; init; }

    /// <summary>Ended ones since the start of the training, with those of this point.</summary>
    public required long TotalEpisodes { get; init; }

    /// <summary>The steps of the hero in them.</summary>
    public required long TotalSteps { get; init; }

    /// <summary>Those that have ended in this point. The three below add up to them. Can be 0 at the end of a stage.</summary>
    public required long Episodes { get; init; }

    public required long Exits { get; init; }

    public required long Catches { get; init; }

    public required long TurnLimits { get; init; }

    /// <summary>The steps of the hero in the episodes of this point.</summary>
    public required long Steps { get; init; }

    /// <summary>In the same episodes. Null when the point was saved before they were counted.</summary>
    public required CollisionSums? Collisions { get; init; }

    /// <summary>The sides that learn, the hero first.</summary>
    public required IReadOnlyList<PointSideFigures> Sides { get; init; }
}

/// <summary>A side that learns in one point.</summary>
/// <param name="RewardSum">
/// The rewards of the side in the episodes of the point, not discounted. For the enemies that of an episode is the average of all
/// that were placed in it.
/// </param>
/// <param name="RewardEpisodes">How many episodes are in this sum: those in which somebody of the side was placed.</param>
/// <param name="Randomness">
/// See <see cref="LearningFigures"/>, the average of the learnings of the point, weighted by their decisions. Null without a value.
/// </param>
/// <param name="Prediction">As the randomness.</param>
public sealed record PointSideFigures(
    ActorSide Side, double RewardSum, long RewardEpisodes, double? Randomness, double? Prediction);
