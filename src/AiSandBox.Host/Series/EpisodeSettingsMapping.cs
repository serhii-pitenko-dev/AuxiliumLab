using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>What the requests with episode settings have in common. The DTO must be valid.</summary>
internal static class EpisodeSettingsMapping
{
    /// <summary>
    /// What the DTO omits keeps the default of the contracts. Simulation calculates the number of the enemies, see
    /// <see cref="ToAmount(IEpisodeSettingsDto)"/>.
    /// </summary>
    public static MapSettings ToMap(this IEpisodeSettingsDto dto)
    {
        var defaults = new MapSettings();
        return new MapSettings
        {
            Width = dto.Width ?? defaults.Width,
            Height = dto.Height ?? defaults.Height,
            BlockSharePercent = dto.BlockSharePercent ?? defaults.BlockSharePercent,
            EnemyDistance = dto.Enemies?.Distance ?? defaults.EnemyDistance,
        };
    }

    /// <summary>How the number of the enemies is set. Not for a map that is not generated.</summary>
    public static EnemyAmount ToAmount(this IEpisodeSettingsDto dto) => dto.Enemies.ToAmount();

    /// <summary>No enemies when it is omitted.</summary>
    public static EnemyAmount ToAmount(this EnemySettingsDto? dto) => ToAmount(dto?.Way, dto?.Count, dto?.Value);

    /// <summary>The way must be valid, and there must be only the value that belongs to it. An omitted one is 0.</summary>
    public static EnemyAmount ToAmount(string? way, int? count, decimal? value)
    {
        var given = way is null ? EnemyWay.FixedNumber : Enum.Parse<EnemyWay>(way, ignoreCase: true);
        return new EnemyAmount(given, (given == EnemyWay.FixedNumber ? count : value) ?? 0);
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
    /// <param name="amount">How their number is set. Null when the map is not generated.</param>
    /// <param name="map">Null when the map is not generated.</param>
    /// <param name="model">The one they play with. Null without one.</param>
    /// <param name="readyMap">Null when the map is generated.</param>
    public static EnemiesDto ToDto(
        this EnemySettings enemies,
        EnemyAmount? amount,
        MapSettings? map,
        UsedModel? model,
        ReadyMapSource? readyMap = null) => new()
    {
        Way = amount?.Way.ToString(),
        Value = amount.GetValueForDto(),
        Count = readyMap?.EnemyCount ?? map!.EnemyCount,
        Distance = map?.EnemyDistance,
        Speed = enemies.Speed,
        VisionRadius = enemies.VisionRadius,
        Brain = enemies.Brain.ToString(),
        ModelId = enemies.ModelId,
        ModelName = model?.Name,
        ModelDeleted = model?.IsDeleted is true,
    };

    /// <summary>Null for a fixed number, which is in the number. The database fills up the decimals with zeros.</summary>
    public static decimal? GetValueForDto(this EnemyAmount? amount) =>
        amount is null or { Way: EnemyWay.FixedNumber } ? null : RecordingMapping.WithoutZerosAtTheEnd(amount.Value);

    /// <summary>The radius is omitted, and it is not the default one but that of the model.</summary>
    public static bool UsesRadiusOfModel(this IEpisodeSettingsDto dto) => dto.ModelId is not null && dto.VisionRadius is null;

    /// <summary>The same for the enemies.</summary>
    public static bool UsesRadiusOfEnemyModel(this IEpisodeSettingsDto dto) => dto.Enemies.UsesRadiusOfModel();

    public static bool UsesRadiusOfModel(this EnemySettingsDto? dto) => dto is { ModelId: not null, VisionRadius: null };

    /// <summary>Null when it is omitted.</summary>
    public static BrainKind? ToBrain(string? name) =>
        name is null ? null : Enum.Parse<BrainKind>(name, ignoreCase: true);
}
