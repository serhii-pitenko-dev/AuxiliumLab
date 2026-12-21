using System.Collections;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The cells of one observation: the shared cells of the world, which never change, with one of them replaced by the
/// actor's cell. So an observation costs the same on every grid size and stays as it was.
/// </summary>
internal sealed class VisibleCells(VisibleCell[] sharedCells, int actorIndex, VisibleCell actorCell)
    : IReadOnlyList<VisibleCell>
{
    public int Count => sharedCells.Length;

    public VisibleCell this[int index] => index == actorIndex ? actorCell : sharedCells[index];

    public IEnumerator<VisibleCell> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
