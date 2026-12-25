using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Which cells the hero of an episode has seen up to a step, for viewing. It goes through the steps only as far as somebody
/// reads, and only once. Its size depends on the grid, not on the number of steps. Any number of threads can read; they wait
/// for each other, but never the one that adds steps to the episode.
/// </summary>
/// <param name="opaque">See <see cref="FieldOfView.FindOpaqueCells"/>. Never changes.</param>
/// <param name="hero">
/// With a radius of at least 0: who sees the whole map explores nothing. Only its steps count: an enemy explores nothing.
/// </param>
internal sealed class ExploredCells(GridSize size, bool[] opaque, ViewedActor hero)
{
    private const int NotSeen = int.MaxValue;

    /// <summary>Protects all fields. Only for readers.</summary>
    private readonly Lock gate = new();

    /// <summary>
    /// For each cell the step in which it was seen for the first time, 0 for the initial state. A value never changes again, so
    /// it is right for a reader of an earlier step too. Null until the first read.
    /// </summary>
    private int[]? firstSeen;

    /// <summary>For each cell whether the hero has stood in it: from there it always sees the same.</summary>
    private bool[] stood = [];

    /// <summary>The last step that <see cref="firstSeen"/> knows.</summary>
    private int lastStep;

    /// <summary>The number of views that were calculated, for the tests.</summary>
    internal int CalculatedViews { get; private set; }

    /// <summary>All cells that were seen from the initial state up to this step, that of the step included.</summary>
    /// <param name="steps">The steps of the episode from the first one on, at least up to this one.</param>
    /// <param name="step">0 for the initial state.</param>
    public IReadOnlyList<CellRun> GetExplored(ReadOnlySpan<ViewedStep> steps, int step)
    {
        var cells = new List<int>();
        lock (gate)
        {
            var seen = GoTo(steps, step);
            for (var cell = 0; cell < seen.Length; cell++)
            {
                if (seen[cell] <= step)
                {
                    cells.Add(cell);
                }
            }
        }

        return FieldOfView.ToRuns(size, [.. cells]);
    }

    /// <summary>For each of some steps in a row the cells that were seen in it for the first time.</summary>
    /// <param name="steps">The steps of the episode from the first one on, at least up to the last one of these.</param>
    /// <param name="first">The number of the first one, at least 1.</param>
    /// <param name="count">How many.</param>
    public IReadOnlyList<CellRun>[] GetNewlySeen(ReadOnlySpan<ViewedStep> steps, int first, int count)
    {
        var cells = new List<int>?[count];
        lock (gate)
        {
            var seen = GoTo(steps, first + count - 1);
            for (var cell = 0; cell < seen.Length; cell++)
            {
                if (seen[cell] >= first && seen[cell] < first + count)
                {
                    (cells[seen[cell] - first] ??= []).Add(cell);
                }
            }
        }

        return [.. cells.Select(found => found is null ? [] : FieldOfView.ToRuns(size, [.. found]))];
    }

    /// <summary>Goes forward to this step when nobody was there yet, and returns <see cref="firstSeen"/>.</summary>
    private int[] GoTo(ReadOnlySpan<ViewedStep> steps, int step)
    {
        if (firstSeen is null)
        {
            stood = new bool[size.CellCount];
            firstSeen = new int[size.CellCount];
            Array.Fill(firstSeen, NotSeen);
            LookFrom(hero.Start, 0, firstSeen);
        }

        while (lastStep < step)
        {
            // The step with the number n is at the index n - 1.
            var next = steps[lastStep];
            if (next.ActorId.Value == hero.Id)
            {
                LookFrom(ViewedEpisode.GetActorCellAfter(next), lastStep + 1, firstSeen);
            }

            lastStep++;
        }

        return firstSeen;
    }

    private void LookFrom(Position actor, int step, int[] seen)
    {
        var place = size.IndexOf(actor);
        if (stood[place])
        {
            return;
        }

        foreach (var cell in FieldOfView.FindVisibleCells(size, opaque, actor, hero.VisionRadius))
        {
            seen[cell] = Math.Min(seen[cell], step);
        }

        stood[place] = true;
        CalculatedViews++;
    }
}
