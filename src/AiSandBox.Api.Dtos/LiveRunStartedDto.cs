namespace AiSandBox.Api.Dtos;

/// <param name="Id">The id of the new live run. Never used again.</param>
/// <param name="Seed">The seed that is used, given or random.</param>
public sealed record LiveRunStartedDto(Guid Id, long Seed);
