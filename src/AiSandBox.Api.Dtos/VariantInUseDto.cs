namespace AiSandBox.Api.Dtos;

/// <summary>
/// A training that an experiment could not be deleted with, because its model is used. In the field <c>variants</c> of the errors
/// ExperimentInUse and ExperimentPartlyDeleted.
/// </summary>
/// <param name="TrainingId">Also the id of its model.</param>
/// <param name="Variant">Its number in the experiment.</param>
/// <param name="Name">Of the training.</param>
/// <param name="SeriesIds">The series with the model that have not ended.</param>
/// <param name="PresetNames">The presets with it.</param>
/// <param name="TrainingNames">The waiting and running trainings that play against it.</param>
public sealed record VariantInUseDto(
    long TrainingId,
    int Variant,
    string Name,
    IReadOnlyList<long> SeriesIds,
    IReadOnlyList<string> PresetNames,
    IReadOnlyList<string> TrainingNames);
