namespace AiSandBox.Api.Dtos;

/// <summary>One of the values of <see cref="StartTrainingDto.Learns"/>.</summary>
public sealed record TrainingModeDto
{
    public required string Learns { get; init; }

    /// <summary>The sides that learn, see <see cref="ActorSides"/>, the hero first.</summary>
    public required IReadOnlyList<string> Sides { get; init; }

    /// <summary>In a training with enemies.</summary>
    public required bool CanHaveStagesWithoutEnemies { get; init; }

    /// <summary>The default of a stage.</summary>
    public required int Episodes { get; init; }

    /// <summary>What a training without enemies gets. Null when this mode needs at least one enemy.</summary>
    public required TrainingDefaultsDto? WithoutEnemies { get; init; }

    public required TrainingDefaultsDto WithEnemies { get; init; }
}
