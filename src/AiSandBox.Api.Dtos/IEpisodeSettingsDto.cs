namespace AiSandBox.Api.Dtos;

/// <summary>
/// The settings of an episode on a generated map, as requests have them. Host fills in the default of an omitted one. The
/// limits and defaults are in <see cref="OptionsDto"/>.
/// </summary>
public interface IEpisodeSettingsDto
{
    int? Width { get; }

    int? Height { get; }

    /// <summary>Whole percent of the cells without the actor's and the exit's.</summary>
    int? BlockSharePercent { get; }

    int? MaxTurns { get; }

    /// <summary>The number of steps in a turn.</summary>
    int? ActorSpeed { get; }

    /// <summary>How far the actor sees, in cells. -1: the whole map.</summary>
    int? VisionRadius { get; }

    string? Brain { get; }

    /// <summary>
    /// The id of a <see cref="ModelDto"/> of the hero. Given exactly with the brain TrainedModel. The vision radius is then the one
    /// of the model: omitted it is filled in, another one is refused.
    /// </summary>
    long? ModelId { get; }

    /// <summary>Omitted: no enemies.</summary>
    EnemySettingsDto? Enemies { get; }
}
