namespace AiSandBox.Api.Dtos;

/// <summary>One line in the list of experiments.</summary>
public sealed record ExperimentSummaryDto
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>See <see cref="TrainingDefaultsDto.VaryingSettings"/>, in the order of the start.</summary>
    public required IReadOnlyList<string> VaryingSettings { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required ExperimentStatusDto Status { get; init; }
}
