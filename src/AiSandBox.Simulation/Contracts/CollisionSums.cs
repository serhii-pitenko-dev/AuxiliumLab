namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// How often the actors were in the way of something in some ended episodes. Where it is missing, it was not counted yet, which
/// is not 0.
/// </summary>
/// <param name="BlockedSteps">Steps of the hero that a block or the edge has stopped.</param>
/// <param name="WalkedIntoEnemy">See <see cref="EpisodeResult.WalkedIntoEnemy"/>.</param>
/// <param name="EnemySteps">All steps of all enemies.</param>
/// <param name="EnemyStepsBlockedByEnemy">Those among them that another enemy has stopped.</param>
public sealed record CollisionSums(
    long BlockedSteps, long WalkedIntoEnemy, long EnemySteps, long EnemyStepsBlockedByEnemy)
{
    /// <summary>Of no episode.</summary>
    public static CollisionSums Zero { get; } = new(0, 0, 0, 0);

    internal static CollisionSums Of(EpisodeResult result) => new(
        result.BlockedSteps,
        result.WalkedIntoEnemy ? 1 : 0,
        result.AllSteps - result.Steps,
        result.EnemyStepsBlockedByEnemy);

    public static CollisionSums operator +(CollisionSums left, CollisionSums right) => new(
        left.BlockedSteps + right.BlockedSteps,
        left.WalkedIntoEnemy + right.WalkedIntoEnemy,
        left.EnemySteps + right.EnemySteps,
        left.EnemyStepsBlockedByEnemy + right.EnemyStepsBlockedByEnemy);

    public static CollisionSums operator -(CollisionSums left, CollisionSums right) => new(
        left.BlockedSteps - right.BlockedSteps,
        left.WalkedIntoEnemy - right.WalkedIntoEnemy,
        left.EnemySteps - right.EnemySteps,
        left.EnemyStepsBlockedByEnemy - right.EnemyStepsBlockedByEnemy);
}
