namespace AiSandBox.Api.Dtos;

/// <summary>The experiment that a training belongs to.</summary>
/// <param name="Id">Of the experiment.</param>
/// <param name="Name">Of the experiment.</param>
/// <param name="Variant">The number of the training in it, from 1. A new name of the training does not change it.</param>
public sealed record TrainingExperimentDto(long Id, string Name, int Variant);
