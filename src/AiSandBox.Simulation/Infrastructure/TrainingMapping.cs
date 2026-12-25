using System.Text.Json;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class TrainingMapping : IEntityTypeConfiguration<Training>
{
    internal const string Table = "trainings";
    internal const string IdColumn = "id";

    /// <summary>Its violation is a repeated start, see <see cref="DatabaseErrors"/>.</summary>
    internal const string RequestKeyIndex = "IX_trainings_request_key";

    /// <summary>Its violation is a taken name, see <see cref="DatabaseErrors"/>.</summary>
    internal const string NameIndex = "IX_trainings_normalized_name";

    public void Configure(EntityTypeBuilder<Training> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(training => training.Id);
        builder.HasIndex(training => new { training.State, training.QueuePosition });

        // Many trainings can have none: nulls are not equal for a unique index.
        builder.HasIndex(training => training.RequestKey).IsUnique().HasDatabaseName(RequestKeyIndex);
        builder.HasIndex(training => training.NormalizedName).IsUnique().HasDatabaseName(NameIndex);
        builder.HasMany(training => training.Stages)
            .WithOne()
            .HasForeignKey(stage => stage.TrainingId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(training => training.RunningStage);
        builder.Ignore(training => training.ModelRadius);

        builder.Property(training => training.Id).HasColumnName(IdColumn);
        builder.Property(training => training.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.Property(training => training.RequestKey)
            .HasColumnName("request_key").HasMaxLength(TrainingLimits.MaxRequestKeyLength);
        builder.Property(training => training.Name).HasColumnName("name").HasMaxLength(TrainingLimits.MaxNameLength);
        builder.Property(training => training.NormalizedName)
            .HasColumnName("normalized_name").HasMaxLength(TrainingLimits.MaxNameLength);
        builder.ComplexProperty(training => training.Settings, settings =>
        {
            settings.Property(item => item.LargestMap).HasColumnName("largest_map");
            settings.Property(item => item.BlockSharePercent).HasColumnName("block_share_percent");
            settings.Property(item => item.ActorSpeed).HasColumnName("actor_speed");
            settings.Property(item => item.VisionRadius).HasColumnName("vision_radius");
            settings.Property(item => item.ExitReward).HasColumnName("exit_reward").HasPrecision(5, 2);
            settings.Property(item => item.Penalty).HasColumnName("penalty").HasPrecision(5, 2);
            settings.Property(item => item.ThresholdPercent).HasColumnName("threshold_percent");
        });
        builder.Property(training => training.Seed).HasColumnName("seed");
        builder.Property(training => training.State).HasColumnName("state");
        builder.Property(training => training.QueuePosition).HasColumnName("queue_position");
        builder.Property(training => training.Trainer)
            .HasColumnName("trainer")
            .HasColumnType("jsonb")
            .HasConversion(
                trainer => JsonSerializer.Serialize(trainer, JsonSerializerOptions.Default),
                text => JsonSerializer.Deserialize<TrainerStarted>(text, JsonSerializerOptions.Default)!);
        builder.Property(training => training.Created).HasColumnName("created");
        builder.Property(training => training.Started).HasColumnName("started");
        builder.Property(training => training.Ended).HasColumnName("ended");
        builder.Property(training => training.ThresholdNotReached).HasColumnName("threshold_not_reached");

        // An optional group: all its columns are null when the training has not failed.
        builder.ComplexProperty(training => training.Failure, failure =>
        {
            failure.Property(item => item!.Reason).HasColumnName("failure_reason");
            failure.Property(item => item!.Time).HasColumnName("failure_time");
            failure.Property(item => item!.Stage).HasColumnName("failure_stage");
            failure.Property(item => item!.Episodes).HasColumnName("failure_episodes");
            failure.Property(item => item!.TraceId).HasColumnName("failure_trace_id").HasMaxLength(32);
            failure.Property(item => item!.TrainerText)
                .HasColumnName("failure_trainer_text").HasMaxLength(TrainingLimits.MaxTrainerTextLength);
        });
    }
}
