namespace AiSandBox.Api.Dtos;

/// <summary>A stage of a <see cref="StartTrainingDto"/>. Only the side is required.</summary>
public sealed record StartTrainingStageDto
{
    /// <summary>Of the square map.</summary>
    public int? Side { get; init; }

    public int? Episodes { get; init; }

    /// <summary>Omitted: a multiple of the side. Turns x speed is limited too.</summary>
    public int? MaxTurns { get; init; }
}
