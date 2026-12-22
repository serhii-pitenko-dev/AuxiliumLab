namespace AiSandBox.Api.Dtos;

/// <param name="Id">The id of the new series.</param>
/// <param name="Seed">The seed that is used, given or random.</param>
public sealed record SeriesStartedDto(long Id, long Seed);
