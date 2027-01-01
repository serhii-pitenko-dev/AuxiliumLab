namespace AiSandBox.Api.Dtos;

/// <summary>A new experiment: several trainings that differ only in the settings that vary.</summary>
public sealed record StartExperimentDto
{
    /// <summary>
    /// 1 to 46 characters without spaces at its ends. Unique among the experiments, ignoring case. The trainings are called like it
    /// with their number, <c>Name v1</c>, and these names must be free too. Omitted: made from the common settings.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>Required. The number of trainings, 2 to 10.</summary>
    public int? Variants { get; init; }

    /// <summary>
    /// What all variants have in common, also the stages and the seed. Omitted: all defaults. Its name must be omitted, and so must
    /// every setting that varies. The vision radius of a side counts only for the variants in which it plays without a model. Stages,
    /// turns and marks that are omitted are made once for all, with the values of variant 1.
    /// </summary>
    public StartTrainingDto? Training { get; init; }

    /// <summary>Required, at least one. Each setting only once.</summary>
    public IReadOnlyList<VaryingSettingDto?>? Settings { get; init; }
}
