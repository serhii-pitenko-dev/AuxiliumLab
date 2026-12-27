using AiSandBox.Simulation.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal static class CollisionMapping
{
    /// <summary>An optional group: all columns are null when nothing was counted.</summary>
    public static void HasCollisionColumns(this ComplexPropertyBuilder<CollisionSums> collisions, string prefix = "")
    {
        collisions.Property(item => item.BlockedSteps).HasColumnName($"{prefix}blocked_steps");
        collisions.Property(item => item.WalkedIntoEnemy).HasColumnName($"{prefix}walked_into_enemy");
        collisions.Property(item => item.EnemySteps).HasColumnName($"{prefix}enemy_steps");
        collisions.Property(item => item.EnemyStepsBlockedByEnemy).HasColumnName($"{prefix}enemy_steps_blocked_by_enemy");
    }
}
