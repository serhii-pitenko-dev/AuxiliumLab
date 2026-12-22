using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SavedReadyMapMapping : IEntityTypeConfiguration<SavedReadyMap>
{
    public void Configure(EntityTypeBuilder<SavedReadyMap> builder)
    {
        builder.ToTable("ready_maps");
        builder.HasKey(map => map.SeriesId);

        // With the navigation EF Core fills in the id of a new series, so both are saved at once.
        builder.HasOne(map => map.Series).WithOne()
            .HasForeignKey<SavedReadyMap>(map => map.SeriesId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(map => map.SeriesId).HasColumnName("series_id");
        builder.Property(map => map.FormatVersion).HasColumnName("format_version");
        builder.Property(map => map.Body).IsJsonBody();
    }
}
