using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesMapping : IEntityTypeConfiguration<Series>
{
    public void Configure(EntityTypeBuilder<Series> builder)
    {
        builder.ToTable("series");
        builder.HasKey(series => series.Id);
        builder.HasIndex(series => new { series.State, series.QueuePosition });
        builder.Ignore(series => series.Left);

        builder.Property(series => series.Id).HasColumnName("id");
        builder.ComplexProperty(series => series.Settings, settings =>
        {
            settings.Property(item => item.Episodes).HasColumnName("episodes");
            settings.ComplexProperty(item => item.Map, map =>
            {
                map.Property(item => item.Width).HasColumnName("map_width");
                map.Property(item => item.Height).HasColumnName("map_height");
                map.Property(item => item.BlockSharePercent).HasColumnName("map_block_share_percent");
            });
            settings.Property(item => item.MaxTurns).HasColumnName("max_turns");
            settings.Property(item => item.ActorSpeed).HasColumnName("actor_speed");
            settings.Property(item => item.ActorBrain).HasColumnName("actor_brain");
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

        // A save that was given up can still be committed later. With the token, either the recovery sees it or it fails
        // as a whole. Npgsql maps it to the system column xmin, so the table has no column for it.
        builder.Property<uint>("Version").IsRowVersion();
    }
}
