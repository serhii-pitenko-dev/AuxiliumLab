namespace AiSandBox.Api.Dtos;

/// <summary>The limits and defaults of <see cref="EnemySettingsDto"/>.</summary>
public sealed record EnemyOptionsDto
{
    /// <summary>How the number can be set. The first one is that of a request without a way.</summary>
    public required IReadOnlyList<string> Ways { get; init; }

    /// <summary>
    /// Of a fixed number. The maximum is also the most enemies on a map in every other way. A small map has room for fewer.
    /// </summary>
    public required LimitsDto Count { get; init; }

    /// <summary>Of the value in the other ways. Many maps allow only a part of it, because of the most enemies and the room.</summary>
    public required DecimalLimitsDto Value { get; init; }

    /// <summary>The most decimals of the value.</summary>
    public required int ValueDecimals { get; init; }

    public required LimitsDto Distance { get; init; }

    public required LimitsDto Speed { get; init; }

    /// <summary>The minimum -1 is the whole map.</summary>
    public required LimitsDto VisionRadius { get; init; }

    /// <summary>
    /// The brains that can play an enemy. TrainedModel needs a model of the enemies. Those of the hero are <see cref="OptionsDto.Brains"/>.
    /// </summary>
    public required IReadOnlyList<string> Brains { get; init; }

    public required string DefaultBrain { get; init; }
}
