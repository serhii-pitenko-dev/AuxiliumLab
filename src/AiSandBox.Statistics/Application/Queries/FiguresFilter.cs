using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Application.Queries;

/// <summary>Which series the list of figures has: the same for its pages and for all its ids.</summary>
internal static class FiguresFilter
{
    public static readonly SeriesFilter Completed = new() { States = [SeriesState.Completed] };
}
