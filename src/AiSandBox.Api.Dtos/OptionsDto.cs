namespace AiSandBox.Api.Dtos;

/// <summary>What the forms need to know: the limits and defaults that Host uses. A seed is any 64-bit number.</summary>
public sealed record OptionsDto
{
    /// <summary>The number of logical processors of Host's computer.</summary>
    public required int Processors { get; init; }

    /// <summary>The brains that can play the hero. TrainedModel needs one of the hero, see <see cref="ModelDto"/>.</summary>
    public required IReadOnlyList<string> Brains { get; init; }

    public required string DefaultBrain { get; init; }

    /// <summary>The number of episodes of a series.</summary>
    public required LimitsDto Episodes { get; init; }

    public required LimitsDto Width { get; init; }

    public required LimitsDto Height { get; init; }

    public required LimitsDto BlockSharePercent { get; init; }

    public required LimitsDto MaxTurns { get; init; }

    public required LimitsDto ActorSpeed { get; init; }

    /// <summary>The minimum -1 is the whole map.</summary>
    public required LimitsDto VisionRadius { get; init; }

    /// <summary>The default is what a series without a number of its own would get now.</summary>
    public required LimitsDto Threads { get; init; }

    public required EnemyOptionsDto Enemies { get; init; }

    /// <summary>
    /// The most steps of all actors in the longest episode: turns x (speed of the hero + number of enemies x speed of the
    /// enemies). With a map that is not generated its own enemies count.
    /// </summary>
    public required int MaxEpisodeSteps { get; init; }

    public required RecordingOptionsDto Recording { get; init; }

    public required TrainingOptionsDto Training { get; init; }
}
