namespace AiSandBox.Simulation.Contracts;

/// <summary>A page of the series.</summary>
/// <param name="Items">The highest id first.</param>
/// <param name="Total">The number of all series that meet the filter, from the same moment.</param>
public sealed record SeriesList(IReadOnlyList<SeriesProgress> Items, int Total);
