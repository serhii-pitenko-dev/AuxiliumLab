using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesMapping : IEntityTypeConfiguration<Series>
{
    /// <summary>Its violation is a repeated start, see <see cref="DatabaseErrors"/>.</summary>
    internal const string RequestKeyIndex = "IX_series_request_key";

    public void Configure(EntityTypeBuilder<Series> builder)
    {
        builder.ToTable("series");
        builder.HasKey(series => series.Id);
        builder.HasIndex(series => new { series.State, series.QueuePosition });

        // Many series can have none: nulls are not equal for a unique index.
        builder.HasIndex(series => series.RequestKey).IsUnique().HasDatabaseName(RequestKeyIndex);
        builder.Ignore(series => series.Left);
        builder.Ignore(series => series.HasEnded);

        builder.Property(series => series.Id).HasColumnName("id");
        builder.Property(series => series.RequestKey)
            .HasColumnName("request_key").HasMaxLength(SeriesLimits.MaxRequestKeyLength);
        builder.ComplexProperty(series => series.Settings, settings =>
        {
            settings.Property(item => item.Episodes).HasColumnName("episodes");
            settings.ComplexProperty(item => item.Map, map =>
            {
                map.Property(item => item!.Width).HasColumnName("map_width");
                map.Property(item => item!.Height).HasColumnName("map_height");
                map.Property(item => item!.BlockSharePercent).HasColumnName("map_block_share_percent");
                map.Property(item => item!.EnemyCount).HasColumnName("map_enemy_count");
                map.Property(item => item!.EnemyDistance).HasColumnName("map_enemy_distance");
            });

            // Null, with all its columns, when the map is a ready one.
            settings.ComplexProperty(item => item.EnemyAmount, amount => amount.HasEnemyAmountColumns());
            settings.Property(item => item.MaxTurns).HasColumnName("max_turns");
            settings.Property(item => item.ActorSpeed).HasColumnName("actor_speed");
            settings.Property(item => item.VisionRadius).HasColumnName("vision_radius");
            settings.Property(item => item.ActorBrain).HasColumnName("actor_brain");

            // Not a foreign key: a series that has ended keeps the id when the training is deleted.
            settings.Property(item => item.ModelId).HasColumnName("model_id");
            settings.ComplexProperty(item => item.Enemies, enemies =>
            {
                enemies.Property(item => item.Speed).HasColumnName("enemy_speed");
                enemies.Property(item => item.VisionRadius).HasColumnName("enemy_vision_radius");
                enemies.Property(item => item.Brain).HasColumnName("enemy_brain");
                enemies.Property(item => item.ModelId).HasColumnName("enemy_model_id");
            });
        });

        // Optional groups: all their columns are null when the group is.
        builder.ComplexProperty(series => series.ReadyMap, readyMap =>
        {
            readyMap.Property(item => item!.Width).HasColumnName("ready_map_width");
            readyMap.Property(item => item!.Height).HasColumnName("ready_map_height");
            readyMap.Property(item => item!.EnemyCount).HasColumnName("ready_map_enemy_count");
            readyMap.ComplexProperty(item => item!.From, from =>
            {
                from.Property(item => item!.SeriesId).HasColumnName("ready_map_series_id");
                from.Property(item => item!.Episode).HasColumnName("ready_map_episode");
                from.Property(item => item!.Step).HasColumnName("ready_map_step");
            });
        });
        builder.ComplexProperty(series => series.Recording, recording =>
        {
            recording.Property(item => item!.Outcome).HasColumnName("recording_outcome");
            recording.Property(item => item!.StepsFrom).HasColumnName("recording_steps_from");
            recording.Property(item => item!.StepsTo).HasColumnName("recording_steps_to");
            recording.Property(item => item!.PathFrom).HasColumnName("recording_path_from").HasPrecision(8, 2);
            recording.Property(item => item!.PathTo).HasColumnName("recording_path_to").HasPrecision(8, 2);
            recording.Property(item => item!.Maximum).HasColumnName("recording_maximum");
            recording.Property(item => item!.WithProbabilities).HasColumnName("recording_with_probabilities");
        });
        builder.Property(series => series.Seed).HasColumnName("seed");
        builder.Property(series => series.RequestedThreads).HasColumnName("requested_threads");
        builder.Property(series => series.UsedThreads).HasColumnName("used_threads");
        builder.Property(series => series.State).HasColumnName("state");
        builder.Property(series => series.QueuePosition).HasColumnName("queue_position");
        builder.Property(series => series.Won).HasColumnName("won");
        builder.Property(series => series.Lost).HasColumnName("lost");
        builder.Property(series => series.Failed).HasColumnName("failed");
        builder.Property(series => series.RunningTime).HasColumnName("running_time");
        builder.Property(series => series.LatestRunEpisodes).HasColumnName("latest_run_episodes");
        builder.Property(series => series.LatestRunTime).HasColumnName("latest_run_time");
        builder.Property(series => series.Created).HasColumnName("created");
        builder.Property(series => series.FirstStarted).HasColumnName("first_started");
        builder.Property(series => series.Ended).HasColumnName("ended");
        builder.Property(series => series.FailureReason).HasColumnName("failure_reason");
        builder.Property(series => series.LastErrorCode).HasColumnName("last_error_code");
        builder.Property(series => series.DeletedModelName)
            .HasColumnName("deleted_model_name").HasMaxLength(TrainingLimits.MaxNameLength);
        builder.Property(series => series.DeletedEnemyModelName)
            .HasColumnName("deleted_enemy_model_name").HasMaxLength(TrainingLimits.MaxNameLength);

        // A save that was given up can still be committed later. With the token, either the recovery sees it or it fails
        // as a whole. Npgsql maps it to the system column xmin, so the table has no column for it.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
