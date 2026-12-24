using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The settings of an episode as the fields of a form have them. The value of an empty field is null.</summary>
public sealed record EpisodeSettings
{
    public int? Width { get; set; }

    public int? Height { get; set; }

    public int? BlockSharePercent { get; set; }

    public int? MaxTurns { get; set; }

    public int? ActorSpeed { get; set; }

    public int? VisionRadius { get; set; }

    public string? Brain { get; set; }

    /// <summary>Only with the brain <see cref="Api.Brains.TrainedModel"/>.</summary>
    public long? ModelId { get; set; }

    /// <summary>The defaults of Host.</summary>
    internal static EpisodeSettings From(OptionsDto options) => new()
    {
        Width = options.Width.Default,
        Height = options.Height.Default,
        BlockSharePercent = options.BlockSharePercent.Default,
        MaxTurns = options.MaxTurns.Default,
        ActorSpeed = options.ActorSpeed.Default,
        VisionRadius = options.VisionRadius.Default,
        Brain = options.DefaultBrain,
    };

    internal static EpisodeSettings From(PresetDto preset) => new()
    {
        Width = preset.Width,
        Height = preset.Height,
        BlockSharePercent = preset.BlockSharePercent,
        MaxTurns = preset.MaxTurns,
        ActorSpeed = preset.ActorSpeed,
        VisionRadius = preset.VisionRadius,
        Brain = preset.Brain,
        ModelId = preset.ModelId,
    };
}
