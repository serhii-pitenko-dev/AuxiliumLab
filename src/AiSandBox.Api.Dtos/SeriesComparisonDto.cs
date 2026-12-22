namespace AiSandBox.Api.Dtos;

/// <param name="SameConditions">
/// All series have the same settings except the brain, the same number of episodes and the same maps.
/// </param>
/// <param name="Series">In the order of the request.</param>
public sealed record SeriesComparisonDto(bool SameConditions, IReadOnlyList<SeriesFiguresDto> Series);
