namespace AiSandBox.Api.Dtos;

/// <summary>A setting of an experiment with its value in every variant. Either numbers or brains are given.</summary>
public sealed record VaryingSettingDto
{
    /// <summary>One of <see cref="TrainingDefaultsDto.VaryingSettings"/>.</summary>
    public string? Setting { get; init; }

    /// <summary>
    /// For every setting that is no brain: one for each variant, with the limits that the setting has in a
    /// <see cref="StartTrainingDto"/>. The value of the enemies is that of their way and must be above 0. Null only for a vision
    /// radius, exactly in the variants in which this side plays with a model.
    /// </summary>
    public IReadOnlyList<decimal?>? Numbers { get; init; }

    /// <summary>Only for the brain of a side: one for each variant.</summary>
    public IReadOnlyList<VaryingBrainDto?>? Brains { get; init; }
}

/// <summary>The brain of a side in one variant.</summary>
public sealed record VaryingBrainDto
{
    /// <summary>Required, one of those that this side can have.</summary>
    public string? Brain { get; init; }

    /// <summary>The id of a <see cref="ModelDto"/> of this side. Given exactly with the brain TrainedModel.</summary>
    public long? ModelId { get; init; }
}
