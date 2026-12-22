using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SavedRecordingMapping : IEntityTypeConfiguration<SavedRecording>
{
    public void Configure(EntityTypeBuilder<SavedRecording> builder)
    {
        builder.ToTable("recordings");
        builder.HasKey(recording => new { recording.SeriesId, recording.Number });

        // Not to the series: so the database itself refuses a recording without its result.
        builder.HasOne<SeriesEpisodeResult>().WithOne()
            .HasForeignKey<SavedRecording>(recording => new { recording.SeriesId, recording.Number })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(recording => recording.SeriesId).HasColumnName("series_id");
        builder.Property(recording => recording.Number).HasColumnName("number");
        builder.Property(recording => recording.FormatVersion).HasColumnName("format_version");
        builder.Property(recording => recording.Saved).HasColumnName("saved");
        builder.Property(recording => recording.Body).IsJsonBody();
    }
}
