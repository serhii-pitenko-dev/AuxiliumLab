using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SavedPresetMapping : IEntityTypeConfiguration<SavedPreset>
{
    internal const string Table = "presets";

    /// <summary>Its violation is a taken name, see <see cref="DatabaseErrors"/>.</summary>
    internal const string NameIndex = "IX_presets_normalized_name";

    public void Configure(EntityTypeBuilder<SavedPreset> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(preset => preset.Id);
        builder.HasIndex(preset => preset.NormalizedName).IsUnique().HasDatabaseName(NameIndex);

        builder.Property(preset => preset.Id).HasColumnName("id");
        builder.Property(preset => preset.Name).HasColumnName("name").HasMaxLength(PresetLimits.MaxNameLength);
        builder.Property(preset => preset.NormalizedName)
            .HasColumnName("normalized_name").HasMaxLength(PresetLimits.MaxNameLength);
        builder.ComplexProperty(preset => preset.Settings, settings =>
        {
            settings.ComplexProperty(item => item.Map, map =>
            {
                map.Property(item => item.Width).HasColumnName("map_width");
                map.Property(item => item.Height).HasColumnName("map_height");
                map.Property(item => item.BlockSharePercent).HasColumnName("map_block_share_percent");

                // Not saved yet: the migration of the enemies adds the columns.
                map.Ignore(item => item.EnemyCount);
                map.Ignore(item => item.EnemyDistance);
            });
            settings.Property(item => item.MaxTurns).HasColumnName("max_turns");
            settings.Property(item => item.ActorSpeed).HasColumnName("actor_speed");
            settings.Property(item => item.VisionRadius).HasColumnName("vision_radius");
            settings.Property(item => item.ActorBrain).HasColumnName("actor_brain");
            settings.Property(item => item.ModelId).HasColumnName("model_id");
            settings.Ignore(item => item.Enemies);
        });
    }
}
