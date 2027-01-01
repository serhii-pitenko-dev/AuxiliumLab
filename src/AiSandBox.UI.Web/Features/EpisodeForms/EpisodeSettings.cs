using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;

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

    /// <summary>What <see cref="EnemyValue"/> means.</summary>
    public EnemyWay EnemyWay { get; set; } = EnemyWay.FixedNumber;

    /// <summary>The number of enemies follows from it, see <see cref="EpisodeForm.EnemyCount"/>.</summary>
    public decimal? EnemyValue { get; set; }

    /// <summary>The smallest one to the hero at the start.</summary>
    public int? EnemyDistance { get; set; }

    public int? EnemySpeed { get; set; }

    public int? EnemyVisionRadius { get; set; }

    public string? EnemyBrain { get; set; }

    /// <summary>The same as <see cref="ModelId"/> for the enemies.</summary>
    public long? EnemyModelId { get; set; }

    /// <summary>The other settings of the enemies have a meaning, and their fields are shown.</summary>
    internal bool HasEnemies => EnemyValue > 0;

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
        EnemyValue = options.Enemies.Count.Default,
        EnemyDistance = options.Enemies.Distance.Default,
        EnemySpeed = options.Enemies.Speed.Default,
        EnemyVisionRadius = options.Enemies.VisionRadius.Default,
        EnemyBrain = options.Enemies.DefaultBrain,
    };

    internal static EpisodeSettings From(PresetDto preset) => new EpisodeSettings
    {
        Width = preset.Width,
        Height = preset.Height,
        BlockSharePercent = preset.BlockSharePercent,
        MaxTurns = preset.MaxTurns,
        ActorSpeed = preset.ActorSpeed,
        VisionRadius = preset.VisionRadius,
        Brain = preset.Brain,
        ModelId = preset.ModelId,
    }.WithEnemies(preset.Enemies);

    internal static EpisodeSettings From(SeriesDto series) => new EpisodeSettings
    {
        Width = series.Width,
        Height = series.Height,
        BlockSharePercent = series.BlockSharePercent,
        MaxTurns = series.MaxTurns,
        ActorSpeed = series.ActorSpeed,
        VisionRadius = series.VisionRadius,
        Brain = series.Brain,
        ModelId = series.ModelId,
    }.WithEnemies(series.Enemies);

    /// <summary>With those of an answer of Host.</summary>
    internal EpisodeSettings WithEnemies(EnemiesDto enemies) => this with
    {
        EnemyWay = EnemyAmounts.GetWay(enemies.Way),
        EnemyValue = enemies.Value ?? enemies.Count,
        EnemyDistance = enemies.Distance,
        EnemySpeed = enemies.Speed,
        EnemyVisionRadius = enemies.VisionRadius,
        EnemyBrain = enemies.Brain,
        EnemyModelId = enemies.ModelId,
    };

    /// <summary>
    /// For a request. Without enemies only the way and the value 0, for a fixed number nothing: the hidden fields can have any
    /// text, and Host saves the defaults.
    /// </summary>
    internal EnemySettingsDto? ToEnemies()
    {
        var amount = EnemyAmounts.ToDto(EnemyWay, EnemyValue);
        if (!HasEnemies)
        {
            return amount.Way is null ? null : amount;
        }

        return amount with
        {
            Distance = EnemyDistance,
            Speed = EnemySpeed,
            VisionRadius = EnemyVisionRadius,
            Brain = EnemyBrain,
            ModelId = EnemyModelId,
        };
    }

    /// <summary>The same episodes. Without enemies their other settings make no difference.</summary>
    internal bool IsSameAs(EpisodeSettings other) => WithoutUnused() == other.WithoutUnused();

    private EpisodeSettings WithoutUnused() => EnemyValue != 0
        ? this
        : this with
        {
            EnemyDistance = null, EnemySpeed = null, EnemyVisionRadius = null, EnemyBrain = null, EnemyModelId = null,
        };
}
