using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesEpisodeResultMapping : IEntityTypeConfiguration<SeriesEpisodeResult>
{
    public void Configure(EntityTypeBuilder<SeriesEpisodeResult> builder)
    {
        builder.ToTable("episode_results");
        builder.HasKey(result => new { result.SeriesId, result.Number });
        builder.HasOne<Series>().WithMany().HasForeignKey(result => result.SeriesId).OnDelete(DeleteBehavior.Cascade);

        // Named one by one, because EF Core does not find properties without a setter.
        builder.Property(result => result.SeriesId).HasColumnName("series_id");
        builder.Property(result => result.Number).HasColumnName("number");
        builder.Property(result => result.Outcome).HasColumnName("outcome");
        builder.Property(result => result.CaughtBy).HasColumnName("caught_by");
        builder.Property(result => result.Turns).HasColumnName("turns");
        builder.Property(result => result.Steps).HasColumnName("steps");
        builder.Property(result => result.AllSteps).HasColumnName("all_steps");
        builder.Property(result => result.BlockedSteps).HasColumnName("blocked_steps");
        builder.Property(result => result.ShortestPath).HasColumnName("shortest_path");
        builder.Property(result => result.WalkedIntoEnemy).HasColumnName("walked_into_enemy");
        builder.Property(result => result.EnemyStepsBlockedByEnemy).HasColumnName("enemy_steps_blocked_by_enemy");
    }
}
