using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Presets;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class PresetMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    public static PresetSettings ToSettings(this SavePresetDto dto)
    {
        var defaults = new PresetSettings();
        return new PresetSettings
        {
            Map = dto.ToMap(),
            EnemyAmount = dto.ToAmount(),
            MaxTurns = dto.MaxTurns ?? defaults.MaxTurns,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            VisionRadius = dto.VisionRadius ?? defaults.VisionRadius,
            ActorBrain = dto.ToBrain() ?? defaults.ActorBrain,
            ModelId = dto.ModelId,
            Enemies = dto.ToEnemies(),
        };
    }

    public static PresetDto ToDto(this Preset preset) => new()
    {
        Id = preset.Id,
        Name = preset.Name,
        Width = preset.Settings.Map.Width,
        Height = preset.Settings.Map.Height,
        BlockSharePercent = preset.Settings.Map.BlockSharePercent,
        MaxTurns = preset.Settings.MaxTurns,
        ActorSpeed = preset.Settings.ActorSpeed,
        VisionRadius = preset.Settings.VisionRadius,
        Brain = preset.Settings.ActorBrain.ToString(),
        ModelId = preset.Settings.ModelId,
        ModelName = preset.ModelName,
        Enemies = preset.Settings.Enemies.ToDto(
            preset.Settings.EnemyAmount,
            preset.Settings.Map,
            preset.EnemyModelName is { } enemyModel ? new UsedModel(enemyModel, IsDeleted: false) : null),
    };
}
