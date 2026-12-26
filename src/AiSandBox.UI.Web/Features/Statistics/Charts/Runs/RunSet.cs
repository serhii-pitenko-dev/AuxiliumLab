using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>The series that were added to the charts, in the order in which they were.</summary>
public sealed class RunSet
{
    /// <summary>The most that the figures can be asked for at once.</summary>
    public const int Max = 30;

    private readonly List<ShownRun> items = [];

    public IReadOnlyList<ShownRun> Items => items;

    /// <summary>How many can still be added.</summary>
    public int Left => Max - items.Count;

    /// <summary>The ids of the series with an equal ready map, as they were at the last read.</summary>
    public IReadOnlyList<IReadOnlyList<long>> ReadyMapGroups { get; private set; } = [];

    public bool Contains(long id) => items.Exists(run => run.Id == id);

    /// <summary>Those that are there already stay as they are.</summary>
    public void Add(IEnumerable<long> ids)
    {
        foreach (var id in ids)
        {
            if (Left > 0 && !Contains(id))
            {
                items.Add(new ShownRun(id));
            }
        }
    }

    public void Remove(ShownRun run) => items.Remove(run);

    /// <summary>Takes an answer. It changes nothing for a series that was removed after the question.</summary>
    /// <param name="asked">The series that it was about.</param>
    /// <param name="answer">Null when none of them is left.</param>
    /// <returns>Those that were taken out, because they do not exist any more or are not completed.</returns>
    public (IReadOnlyList<long> Gone, IReadOnlyList<long> NotCompleted) Take(
        IReadOnlyList<ShownRun> asked, SeriesComparisonDto? answer)
    {
        List<long> gone = [];
        List<long> notCompleted = [];
        var all = (answer?.Series ?? []).ToDictionary(figures => figures.Series.Id);
        ReadyMapGroups = answer?.ReadyMapGroups ?? [];
        foreach (var run in asked.Where(items.Contains))
        {
            if (!all.TryGetValue(run.Id, out var figures))
            {
                gone.Add(run.Id);
                items.Remove(run);
            }
            else if (figures.Series.State != SeriesStates.Completed)
            {
                notCompleted.Add(run.Id);
                items.Remove(run);
            }
            else
            {
                if (run.Figures is null)
                {
                    run.Fill = GetFill(BrainPair.From(figures.Series));
                }

                run.Figures = figures;
            }
        }

        return (gone, notCompleted);
    }

    /// <summary>That of another series with the same pair, which is on the charts already, or a new one.</summary>
    private int GetFill(BrainPair pair)
    {
        var read = items.Where(run => run.Figures is not null).ToList();
        return read.Find(run => BrainPair.From(run.Figures!.Series) == pair)?.Fill
            ?? ChartColors.GetFree(read.Select(run => run.Fill));
    }
}
