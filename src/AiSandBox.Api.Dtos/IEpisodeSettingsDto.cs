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

    string? Brain { get; }
}
