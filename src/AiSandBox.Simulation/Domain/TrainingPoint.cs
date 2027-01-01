using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// What has happened in a training since the point before, in one stage. Made by <see cref="PointRecorder"/> and never changed.
/// Not a part of <see cref="Training"/>, which is loaded without its points.
/// </summary>
internal sealed class TrainingPoint
{
    public required long TrainingId { get; init; }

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

    /// <summary>Those that have ended in this point. The three below add up to them.</summary>
    public required long Episodes { get; init; }

    public required long Exits { get; init; }

    public required long Catches { get; init; }

    public required long TurnLimits { get; init; }

    /// <summary>The steps of the hero in the episodes of this point, from the start of each.</summary>
    public required long Steps { get; init; }

    /// <summary>In the same episodes. Null when the point was saved before feature 0021.</summary>
    public required CollisionSums? Collisions { get; init; }

    /// <summary>Null when the hero does not learn.</summary>
    public required PointOfSide? Hero { get; init; }

    /// <summary>Null when the enemies do not learn.</summary>
    public required PointOfSide? Enemies { get; init; }

    public PointOfSide? GetSide(ActorSide side) => side == ActorSide.Hero ? Hero : Enemies;
}

/// <summary>A point of one side that learns.</summary>
/// <param name="RewardSum">
/// The rewards of the side in the episodes of the point, not discounted. For the enemies that of an episode is the average of all
/// that were placed in it.
/// </param>
/// <param name="RewardEpisodes">How many episodes are in this sum: those in which somebody of the side was placed.</param>
/// <param name="Randomness">See <see cref="LearningFigures"/>, the average of the learnings of the point, weighted by their decisions.</param>
/// <param name="Prediction">As the randomness. Null when no learning of the point has a value.</param>
internal sealed record PointOfSide(double RewardSum, long RewardEpisodes, double? Randomness, double? Prediction);
