namespace AiSandBox.Api.Dtos;

/// <param name="Id">A new one or that of an earlier start with the same key.</param>
/// <param name="Name">Given or made by Host.</param>
/// <param name="Seed">Of all its trainings, given or random.</param>
public sealed record ExperimentStartedDto(long Id, string Name, long Seed);
