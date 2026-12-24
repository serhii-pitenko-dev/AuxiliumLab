namespace AiSandBox.Api.Dtos;

/// <summary>A new training. Host fills in the default of everything that is omitted.</summary>
public sealed record StartTrainingDto
{
    /// <summary>1 to 50 characters without spaces at its ends. Unique, ignoring case. Omitted: made from the settings.</summary>
    public string? Name { get; init; }

    /// <summary>The side of the largest map: 10 to 100, in steps of 10.</summary>
    public int? LargestMap { get; init; }

    /// <summary>Whole percent of the cells without the actor's and the exit's.</summary>
    public int? BlockSharePercent { get; init; }

    /// <summary>The number of steps in a turn.</summary>
    public int? ActorSpeed { get; init; }

    /// <summary>In cells, 1 to 10.</summary>
    public int? VisionRadius { get; init; }

    /// <summary>At most 2 decimals.</summary>
    public decimal? ExitReward { get; init; }

    /// <summary>For a whole episode without the exit, at most 2 decimals. Not above 0.</summary>
    public decimal? Penalty { get; init; }

    /// <summary>The share of found exits that a stage must have, in whole percent.</summary>
    public int? ThresholdPercent { get; init; }

    /// <summary>Any 64-bit number. Omitted: a random one, which the answer returns.</summary>
    public long? Seed { get; init; }

    /// <summary>
    /// Exactly one for every side from 10 up to the largest map, in this order. Omitted: all of them with the defaults.
    /// </summary>
    public IReadOnlyList<StartTrainingStageDto?>? Stages { get; init; }
}
