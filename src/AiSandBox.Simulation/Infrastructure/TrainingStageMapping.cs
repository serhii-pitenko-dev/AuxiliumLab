using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class TrainingStageMapping : IEntityTypeConfiguration<TrainingStage>
{
    public void Configure(EntityTypeBuilder<TrainingStage> builder)
    {
        builder.ToTable("training_stages");
        builder.HasKey(stage => new { stage.TrainingId, stage.Number });
        builder.Ignore(stage => stage.IsFinished);

        builder.Property(stage => stage.TrainingId).HasColumnName("training_id");
        builder.Property(stage => stage.Number).HasColumnName("number").ValueGeneratedNever();
        builder.ComplexProperty(stage => stage.Settings, settings =>
        {
            settings.Property(item => item.Width).HasColumnName("width");
            settings.Property(item => item.Height).HasColumnName("height");
            settings.Property(item => item.Episodes).HasColumnName("wanted_episodes");
            settings.Property(item => item.MaxTurns).HasColumnName("max_turns");
            settings.Property(item => item.WithEnemies).HasColumnName("with_enemies");
            settings.Property(item => item.EnemyCount).HasColumnName("typed_enemy_count");
        });
        builder.Property(stage => stage.Games).HasColumnName("games");
        builder.Property(stage => stage.StepsPerGame).HasColumnName("steps_per_game");
        builder.Property(stage => stage.State).HasColumnName("state");
        builder.Property(stage => stage.Episodes).HasColumnName("episodes");
        builder.Property(stage => stage.LatestEpisodes).HasColumnName("latest_episodes");
        builder.Property(stage => stage.LatestWon).HasColumnName("latest_won");
        builder.Property(stage => stage.LatestWonSteps).HasColumnName("latest_won_steps");
        builder.Property(stage => stage.LatestCaught).HasColumnName("latest_caught");
        builder.Property(stage => stage.LatestSteps).HasColumnName("latest_steps");
        builder.ComplexProperty(
            stage => stage.LatestCollisions, collisions => collisions.HasCollisionColumns(prefix: "latest_"));
        builder.Property(stage => stage.GamesWithFewerEnemies).HasColumnName("games_with_fewer_enemies");
        builder.Property(stage => stage.RunningTime).HasColumnName("running_time");
    }
}
