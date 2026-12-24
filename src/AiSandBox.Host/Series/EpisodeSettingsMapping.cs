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
        };
    }

    /// <summary>Null when it is omitted.</summary>
    public static BrainKind? ToBrain(this IEpisodeSettingsDto dto) =>
        dto.Brain is null ? null : Enum.Parse<BrainKind>(dto.Brain, ignoreCase: true);

    /// <summary>The radius is omitted, and it is not the default one but that of the model.</summary>
    public static bool UsesRadiusOfModel(this IEpisodeSettingsDto dto) => dto.ModelId is not null && dto.VisionRadius is null;
}
