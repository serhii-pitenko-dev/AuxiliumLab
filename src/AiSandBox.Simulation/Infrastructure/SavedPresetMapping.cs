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
                map.Property(item => item.EnemyCount).HasColumnName("map_enemy_count");
                map.Property(item => item.EnemyDistance).HasColumnName("map_enemy_distance");
            });

            // A saved preset always has it.
            settings.ComplexProperty(item => item.EnemyAmount, amount =>
            {
                amount.IsRequired();
                amount.HasEnemyAmountColumns();
            });
            settings.Property(item => item.MaxTurns).HasColumnName("max_turns");
            settings.Property(item => item.ActorSpeed).HasColumnName("actor_speed");
            settings.Property(item => item.VisionRadius).HasColumnName("vision_radius");
            settings.Property(item => item.ActorBrain).HasColumnName("actor_brain");
            settings.Property(item => item.ModelId).HasColumnName("model_id");
            settings.ComplexProperty(item => item.Enemies, enemies =>
            {
                enemies.Property(item => item.Speed).HasColumnName("enemy_speed");
                enemies.Property(item => item.VisionRadius).HasColumnName("enemy_vision_radius");
                enemies.Property(item => item.Brain).HasColumnName("enemy_brain");
                enemies.Property(item => item.ModelId).HasColumnName("enemy_model_id");
            });
        });
    }
}
