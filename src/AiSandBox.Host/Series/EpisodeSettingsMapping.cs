using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>What the requests with episode settings have in common. The DTO must be valid.</summary>
internal static class EpisodeSettingsMapping
{
    /// <summary>What the DTO omits keeps the default of the contracts.</summary>
    public static MapSettings ToMap(this IEpisodeSettingsDto dto)
    {
        var defaults = new MapSettings();
        return new MapSettings
        {
            Width = dto.Width ?? defaults.Width,
            Height = dto.Height ?? defaults.Height,
            BlockSharePercent = dto.BlockSharePercent ?? defaults.BlockSharePercent,
            EnemyCount = dto.Enemies?.Count ?? defaults.EnemyCount,
            EnemyDistance = dto.Enemies?.Distance ?? defaults.EnemyDistance,
        };
    }

    /// <summary>Null when it is omitted.</summary>
    public static BrainKind? ToBrain(this IEpisodeSettingsDto dto) => ToBrain(dto.Brain);

    /// <summary>What the enemies have in common. Their number and distance belong to the map.</summary>
    public static EnemySettings ToEnemies(this IEpisodeSettingsDto dto)
    {
        var defaults = new EnemySettings();
        return new EnemySettings
        {
            Speed = dto.Enemies?.Speed ?? defaults.Speed,
            VisionRadius = dto.Enemies?.VisionRadius ?? defaults.VisionRadius,
            Brain = ToBrain(dto.Enemies?.Brain) ?? defaults.Brain,
            ModelId = dto.Enemies?.ModelId,
        };
    }

    /// <param name="enemies">What they have in common.</param>
    /// <param name="map">Null when the map is not generated.</param>
    /// <param name="model">The one they play with. Null without one.</param>
    /// <param name="readyMap">Null when the map is generated.</param>
    public static EnemiesDto ToDto(
        this EnemySettings enemies, MapSettings? map, UsedModel? model, ReadyMapSource? readyMap = null) => new()
    {
        Count = readyMap?.EnemyCount ?? map!.EnemyCount,
        Distance = map?.EnemyDistance,
        Speed = enemies.Speed,
        VisionRadius = enemies.VisionRadius,
        Brain = enemies.Brain.ToString(),
        ModelId = enemies.ModelId,
        ModelName = model?.Name,
        ModelDeleted = model?.IsDeleted is true,
    };

    /// <summary>The radius is omitted, and it is not the default one but that of the model.</summary>
    public static bool UsesRadiusOfModel(this IEpisodeSettingsDto dto) => dto.ModelId is not null && dto.VisionRadius is null;

    /// <summary>The same for the enemies.</summary>
    public static bool UsesRadiusOfEnemyModel(this IEpisodeSettingsDto dto) => dto.Enemies.UsesRadiusOfModel();

    public static bool UsesRadiusOfModel(this EnemySettingsDto? dto) => dto is { ModelId: not null, VisionRadius: null };

    /// <summary>Null when it is omitted.</summary>
    public static BrainKind? ToBrain(string? name) =>
        name is null ? null : Enum.Parse<BrainKind>(name, ignoreCase: true);
}
