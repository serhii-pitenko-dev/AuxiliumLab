using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class ExperimentMapping : IEntityTypeConfiguration<Experiment>
{
    internal const string Table = "experiments";
    internal const string IdColumn = "id";

    /// <summary>Its violation is a repeated start, see <see cref="DatabaseErrors"/>.</summary>
    internal const string RequestKeyIndex = "IX_experiments_request_key";

    /// <summary>Its violation is a taken name, see <see cref="DatabaseErrors"/>.</summary>
    internal const string NameIndex = "IX_experiments_normalized_name";

    public void Configure(EntityTypeBuilder<Experiment> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(experiment => experiment.Id);
        builder.HasIndex(experiment => experiment.RequestKey).IsUnique().HasDatabaseName(RequestKeyIndex);
        builder.HasIndex(experiment => experiment.NormalizedName).IsUnique().HasDatabaseName(NameIndex);

        builder.Property(experiment => experiment.Id).HasColumnName(IdColumn);
        builder.Property(experiment => experiment.RequestKey)
            .HasColumnName("request_key").HasMaxLength(TrainingLimits.MaxRequestKeyLength);
        builder.Property(experiment => experiment.Name)
            .HasColumnName("name").HasMaxLength(ExperimentLimits.MaxNameLength);
        builder.Property(experiment => experiment.NormalizedName)
            .HasColumnName("normalized_name").HasMaxLength(ExperimentLimits.MaxNameLength);
        builder.Property(experiment => experiment.VariantCount).HasColumnName("variant_count");

        // As text[]. Without HasColumnType: with it the provider can ignore the conversion (npgsql/efcore.pg issue 3636).
        builder.PrimitiveCollection(experiment => experiment.VaryingSettings)
            .HasColumnName("varying_settings")
            .ElementType(element => element.HasConversion<string>());
        builder.Property(experiment => experiment.Created).HasColumnName("created");
    }
}
