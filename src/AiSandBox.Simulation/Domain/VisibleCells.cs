using System.Collections;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The cells of one observation: the visible ones of the shared cells of the world, with one of them replaced by the actor's
/// cell. They are calculated when they are read for the first time, because a step must cost the same with every radius when
/// nobody reads them. Nothing they come from ever changes, so an observation costs the same on every grid size and stays as
/// it was.
/// </summary>
/// <param name="sharedCells">All cells of the grid.</param>
/// <param name="opaque">See <see cref="FieldOfView.FindOpaqueCells"/>.</param>
/// <param name="visionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
internal sealed class VisibleCells(
    GridSize size, VisibleCell[] sharedCells, bool[] opaque, VisibleCell actorCell, int visionRadius)
    : IReadOnlyList<VisibleCell>
{
    private readonly int actorIndex = size.IndexOf(actorCell.Position);

    /// <summary>The indexes of the visible cells. Null until they are needed, and always when the whole map is visible.</summary>
    private int[]? visible;

    public int Count => SeesWholeMap ? sharedCells.Length : GetVisible().Length;

    private bool SeesWholeMap => visionRadius == EpisodeLimits.WholeMapVision;

    public VisibleCell this[int index]
    {
        get
        {
            var cell = SeesWholeMap ? index : GetVisible()[index];
            return cell == actorIndex ? actorCell : sharedCells[cell];
        }
    }

    public IEnumerator<VisibleCell> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Two threads that come first at the same time both calculate the same.</summary>
    private int[] GetVisible()
    {
        if (Volatile.Read(ref visible) is { } known)
        {
            return known;
        }

        var found = FieldOfView.FindVisibleCells(size, opaque, actorCell.Position, visionRadius);
        Volatile.Write(ref visible, found);
        return found;
    }
}
