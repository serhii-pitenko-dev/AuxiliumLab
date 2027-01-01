using System.Collections;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The cells of one observation: the visible ones of the shared cells of the world, with the actors in the cells where they
/// were when the observation was made. They are calculated when they are read for the first time, because a step must cost
/// the same with every radius when nobody reads them. Nothing they come from ever changes, so an observation costs the same
/// on every grid size and stays as it was.
/// </summary>
/// <param name="sharedCells">All cells of the grid, without the actors.</param>
/// <param name="opaque">See <see cref="FieldOfView.FindOpaqueCells"/>.</param>
/// <param name="actors">All actors of the world.</param>
/// <param name="actorCells">The index of the cell of each of them. Belongs to this object.</param>
/// <param name="observer">The place in the list of the actor that looks.</param>
/// <param name="visionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
internal sealed class VisibleCells(
    GridSize size,
    VisibleCell[] sharedCells,
    bool[] opaque,
    VisibleObject[] actors,
    int[] actorCells,
    int observer,
    int visionRadius)
    : IReadOnlyList<VisibleCell>
{
    /// <summary>Null until it is needed.</summary>
    private View? view;

    public int Count => SeesWholeMap ? sharedCells.Length : GetView().Visible!.Length;

    private bool SeesWholeMap => visionRadius == EpisodeLimits.WholeMapVision;

    public VisibleCell this[int index]
    {
        get
        {
            var current = GetView();
            var cell = current.Visible is { } visible ? visible[index] : index;
            var taken = current.TakenCells.AsSpan().IndexOf(cell);
            return taken < 0 ? sharedCells[cell] : current.CellsWithActors[taken];
        }
    }

    /// <param name="cell">The index of a cell of the grid.</param>
    public bool Contains(int cell) => SeesWholeMap || Array.BinarySearch(GetView().Visible!, cell) >= 0;

    public IEnumerator<VisibleCell> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Two threads that come first at the same time both calculate the same.</summary>
    private View GetView()
    {
        if (Volatile.Read(ref view) is { } known)
        {
            return known;
        }

        var found = Look();
        Volatile.Write(ref view, found);
        return found;
    }

    private View Look()
    {
        var visible = SeesWholeMap
            ? null
            : FieldOfView.FindVisibleCells(size, opaque, size.PositionAt(actorCells[observer]), visionRadius);
        var takenCells = new List<int>(1);
        var cellsWithActors = new List<VisibleCell>(1);
        for (var actor = 0; actor < actors.Length; actor++)
        {
            var cell = actorCells[actor];
            if (visible is not null && Array.BinarySearch(visible, cell) < 0)
            {
                continue;
            }

            // Only at the end of an episode two actors are in one cell.
            var taken = takenCells.IndexOf(cell);
            if (taken < 0)
            {
                takenCells.Add(cell);
                cellsWithActors.Add(WithActor(sharedCells[cell], actors[actor]));
            }
            else
            {
                cellsWithActors[taken] = WithActor(cellsWithActors[taken], actors[actor]);
            }
        }

        return new View(visible, [.. takenCells], [.. cellsWithActors]);
    }

    private static VisibleCell WithActor(VisibleCell cell, VisibleObject actor) =>
        cell with { Objects = [.. cell.Objects, actor] };

    /// <param name="Visible">The indexes of the visible cells in ascending order. Null when the whole map is visible.</param>
    /// <param name="TakenCells">The indexes of the visible cells with actors.</param>
    /// <param name="CellsWithActors">For each of them its content.</param>
    private sealed record View(int[]? Visible, int[] TakenCells, VisibleCell[] CellsWithActors);
}
