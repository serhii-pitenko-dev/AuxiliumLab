namespace AiSandBox.Api.Dtos;

/// <param name="SameConditions">
/// All series have the same settings except the brains, the same number of episodes and the same maps, and either all have the
/// same brain of the hero or all have the same brain of the enemies. A model is part of its brain. Always true for one series.
/// </param>
/// <param name="Series">In the order of the request.</param>
/// <param name="ReadyMapGroups">
/// The ids of the series with an equal ready map. Every series with a ready map is in exactly one group, alone when no other has
/// its map. Series with generated maps are in none.
/// </param>
public sealed record SeriesComparisonDto(
    bool SameConditions, IReadOnlyList<SeriesFiguresDto> Series, IReadOnlyList<IReadOnlyList<long>> ReadyMapGroups);
