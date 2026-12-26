namespace AiSandBox.Api.Dtos;

/// <summary>The limits and defaults of <see cref="EnemySettingsDto"/>.</summary>
public sealed record EnemyOptionsDto
{
    public required LimitsDto Count { get; init; }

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
