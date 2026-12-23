namespace AiSandBox.Statistics.Contracts;

/// <summary>A page of the completed series.</summary>
/// <param name="Items">The highest id first.</param>
/// <param name="Total">The number of all completed series, from the same moment as the choice of the items.</param>
public sealed record SeriesFiguresList(IReadOnlyList<SeriesFigures> Items, int Total);
