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

    public int? EnemyCount { get; set; }

    /// <summary>The smallest one to the hero at the start.</summary>
    public int? EnemyDistance { get; set; }

    public int? EnemySpeed { get; set; }

    public int? EnemyVisionRadius { get; set; }

    public string? EnemyBrain { get; set; }

    /// <summary>The same as <see cref="ModelId"/> for the enemies.</summary>
    public long? EnemyModelId { get; set; }

    /// <summary>The other settings of the enemies have a meaning, and their fields are shown.</summary>
    internal bool HasEnemies => EnemyCount > 0;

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
        EnemyCount = options.Enemies.Count.Default,
        EnemyDistance = options.Enemies.Distance.Default,
        EnemySpeed = options.Enemies.Speed.Default,
        EnemyVisionRadius = options.Enemies.VisionRadius.Default,
        EnemyBrain = options.Enemies.DefaultBrain,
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
        EnemyCount = preset.Enemies.Count,
        EnemyDistance = preset.Enemies.Distance,
        EnemySpeed = preset.Enemies.Speed,
        EnemyVisionRadius = preset.Enemies.VisionRadius,
        EnemyBrain = preset.Enemies.Brain,
        EnemyModelId = preset.Enemies.ModelId,
    };

    /// <summary>For a request. Null without enemies: the hidden fields can have any text, and Host saves the defaults.</summary>
    internal EnemySettingsDto? ToEnemies() => !HasEnemies ? null : new EnemySettingsDto
    {
        Count = EnemyCount,
        Distance = EnemyDistance,
        Speed = EnemySpeed,
        VisionRadius = EnemyVisionRadius,
        Brain = EnemyBrain,
        ModelId = EnemyModelId,
    };

    /// <summary>The same episodes. Without enemies their other settings make no difference.</summary>
    internal bool IsSameAs(EpisodeSettings other) => WithoutUnused() == other.WithoutUnused();

    private EpisodeSettings WithoutUnused() => EnemyCount != 0
        ? this
        : this with
        {
            EnemyDistance = null, EnemySpeed = null, EnemyVisionRadius = null, EnemyBrain = null, EnemyModelId = null,
        };
}
