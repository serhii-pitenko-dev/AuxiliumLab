namespace AiSandBox.Api.Dtos;

/// <param name="Id">The id of the series, a new one or that of an earlier start with the same key.</param>
/// <param name="Seed">The seed of this series, given or random.</param>
public sealed record SeriesStartedDto(long Id, long Seed);
