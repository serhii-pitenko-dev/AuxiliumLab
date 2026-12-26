namespace AiSandBox.Statistics.Contracts;

/// <param name="SameConditions">
/// All series have the same settings except the brains, the same number of episodes and the same maps, and either all have the
/// same brain of the hero or all have the same brain of the enemies. A model is part of its brain. Always true for one series.
/// </param>
/// <param name="Series">In the order of the request.</param>
public sealed record SeriesComparison(bool SameConditions, IReadOnlyList<SeriesFigures> Series);
