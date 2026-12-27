namespace AiSandBox.Api.Dtos;

/// <summary>What blocked steps and collisions of the episodes of a point add up to.</summary>
/// <param name="BlockedSteps">Steps of the hero that a block or the edge has stopped.</param>
/// <param name="WalkedIntoEnemy">Episodes that the hero ended by entering the cell of an enemy that it saw before.</param>
/// <param name="EnemySteps">All steps of all enemies.</param>
/// <param name="EnemyStepsBlockedByEnemy">Those among them that another enemy has stopped.</param>
public sealed record CollisionSumsDto(
    long BlockedSteps, long WalkedIntoEnemy, long EnemySteps, long EnemyStepsBlockedByEnemy);
