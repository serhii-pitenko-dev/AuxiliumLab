namespace AiSandBox.Api.Dtos;

/// <summary>An experiment with all its trainings as they were saved at one moment. Only the times left are of now.</summary>
public sealed record ExperimentDto
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>See <see cref="TrainingDefaultsDto.VaryingSettings"/>, in the order of the start.</summary>
    public required IReadOnlyList<string> VaryingSettings { get; init; }

    /// <summary>
    /// Those of <see cref="VaryingSettings"/> that change the game itself and not only what is learned from it: variants with
    /// different values of them have played under different conditions.
    /// </summary>
    public required IReadOnlyList<string> GameSettings { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required ExperimentStatusDto Status { get; init; }

    /// <summary>Null when none of its trainings runs.</summary>
    public required ExperimentTimeLeftDto? TimeLeft { get; init; }

    /// <summary>Those that are left, in the order of their numbers; at least one. All have the same stages and the same seed.</summary>
    public required IReadOnlyList<ExperimentVariantDto> Variants { get; init; }
}

/// <param name="Variant">The number in the experiment, from 1. It has a gap where a training was deleted.</param>
/// <param name="Training">The same as in the answer for this training alone.</param>
public sealed record ExperimentVariantDto(int Variant, TrainingDto Training);

/// <summary>Roughly for the running and all waiting trainings of the experiment.</summary>
/// <param name="Seconds">Not rounded. Null: it is not known yet.</param>
public sealed record ExperimentTimeLeftDto(double? Seconds);
