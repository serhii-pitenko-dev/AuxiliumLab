namespace AiSandBox.Api.Dtos;

/// <summary>Which points of a training are asked for.</summary>
public sealed record TrainingPointsQueryDto
{
    /// <summary>Only points with a higher number. At least 0. Omitted: all.</summary>
    public int After { get; init; }
}
