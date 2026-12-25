namespace AiSandBox.Api.Dtos;

/// <param name="Id">The id of the training, a new one or that of an earlier start with the same key.</param>
/// <param name="Name">The current one, given or made by Host.</param>
/// <param name="Seed">The seed of this training, given or random.</param>
public sealed record TrainingStartedDto(long Id, string Name, long Seed);
