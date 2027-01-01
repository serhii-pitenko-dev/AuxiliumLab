namespace AiSandBox.Api.Dtos;

/// <summary>
/// Which episodes of a series are recorded. An episode must meet all given conditions; both ends of a range are included.
/// </summary>
public sealed record RecordingSettingsDto
{
    /// <summary>ExitReached, TurnLimitReached or Caught. Null: any.</summary>
    public string? Outcome { get; init; }

    /// <summary>Counts the steps of the hero, like all conditions about steps.</summary>
    public int? StepsFrom { get; init; }

    public int? StepsTo { get; init; }

    /// <summary>Steps / shortest path, at most 2 decimals. Only episodes that reached the exit can match.</summary>
    public decimal? PathFrom { get; init; }

    /// <inheritdoc cref="PathFrom"/>
    public decimal? PathTo { get; init; }

    /// <summary>The most recordings of the series. An answer always has it; omitted in a request: 100.</summary>
    public int? Maximum { get; init; }

    /// <summary>
    /// The steps of actors with a trained model have the probabilities of their moves. An answer always has it; omitted in a
    /// request: false.
    /// </summary>
    public bool? WithProbabilities { get; init; }
}
