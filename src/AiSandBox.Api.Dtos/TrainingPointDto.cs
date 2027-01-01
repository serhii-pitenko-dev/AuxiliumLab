namespace AiSandBox.Api.Dtos;

/// <summary>What has happened in a training since the point before, in one stage. A saved point never changes.</summary>
public sealed record TrainingPointDto
{
    /// <summary>From 1, without gaps over all stages.</summary>
    public required int Number { get; init; }

    /// <summary>The number of the stage.</summary>
    public required int Stage { get; init; }

    /// <summary>The running time of the training at the end of the point.</summary>
    public required long RunningMilliseconds { get; init; }

    /// <summary>Ended ones since the start of the training, with those of this point.</summary>
    public required long TotalEpisodes { get; init; }

    /// <summary>The steps of the hero in them.</summary>
    public required long TotalSteps { get; init; }

    /// <summary>Those that have ended in this point. The three below add up to them. Can be 0 at the end of a stage.</summary>
    public required long Episodes { get; init; }

    public required long Exits { get; init; }

    public required long Catches { get; init; }

    public required long TurnLimits { get; init; }

    /// <summary>The steps of the hero in the episodes of this point.</summary>
    public required long Steps { get; init; }

    /// <summary>In the same episodes. Null when they were played before this was counted.</summary>
    public required CollisionSumsDto? Collisions { get; init; }

    /// <summary>The sides that learn, the hero first.</summary>
    public required IReadOnlyList<TrainingPointSideDto> Sides { get; init; }
}
