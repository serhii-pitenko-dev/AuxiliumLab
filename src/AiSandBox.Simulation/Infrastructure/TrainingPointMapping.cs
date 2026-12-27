using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class TrainingPointMapping : IEntityTypeConfiguration<TrainingPoint>
{
    public void Configure(EntityTypeBuilder<TrainingPoint> builder)
    {
        builder.ToTable("training_points");
        builder.HasKey(point => new { point.TrainingId, point.Number });
        builder.HasOne<Training>()
            .WithMany()
            .HasForeignKey(point => point.TrainingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(point => point.TrainingId).HasColumnName("training_id").ValueGeneratedNever();
        builder.Property(point => point.Number).HasColumnName("number").ValueGeneratedNever();
        builder.Property(point => point.Stage).HasColumnName("stage");
        builder.Property(point => point.RunningMilliseconds).HasColumnName("running_ms");
        builder.Property(point => point.TotalEpisodes).HasColumnName("total_episodes");
        builder.Property(point => point.TotalSteps).HasColumnName("total_steps");
        builder.Property(point => point.Episodes).HasColumnName("episodes");
        builder.Property(point => point.Exits).HasColumnName("exits");
        builder.Property(point => point.Catches).HasColumnName("catches");
        builder.Property(point => point.TurnLimits).HasColumnName("turn_limits");
        builder.Property(point => point.Steps).HasColumnName("steps");

        // Optional groups: all their columns are null in a point of before feature 0021, or for a side that does not learn.
        builder.ComplexProperty(point => point.Collisions, collisions => collisions.HasCollisionColumns());
        builder.ComplexProperty(point => point.Hero, side => Configure(side, "hero"));
        builder.ComplexProperty(point => point.Enemies, side => Configure(side, "enemy"));
    }

    private static void Configure(ComplexPropertyBuilder<PointOfSide> side, string prefix)
    {
        side.Property(item => item.RewardSum).HasColumnName($"{prefix}_reward_sum");
        side.Property(item => item.RewardEpisodes).HasColumnName($"{prefix}_reward_episodes");
        side.Property(item => item.Randomness).HasColumnName($"{prefix}_randomness");
        side.Property(item => item.Prediction).HasColumnName($"{prefix}_prediction");
    }
}
