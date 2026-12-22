namespace AiSandBox.Statistics.Contracts;

/// <param name="SameConditions">
/// All series have the same episode settings except the brain, the same number of episodes and the same maps. Always true
/// for one series.
/// </param>
/// <param name="Series">In the order of the request.</param>
public sealed record SeriesComparison(bool SameConditions, IReadOnlyList<SeriesFigures> Series);
