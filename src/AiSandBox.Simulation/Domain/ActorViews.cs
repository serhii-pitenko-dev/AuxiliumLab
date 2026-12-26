using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Goes forward through the steps of an episode and knows what the hero and the enemies see. A view is calculated only when
/// somebody asks, and only for the actors that are in another cell than at the last question. Belongs to one read.
/// </summary>
/// <param name="opaque">See <see cref="FieldOfView.FindOpaqueCells"/>. Never changes.</param>
/// <param name="actors">In the initial state: the hero first, then the enemies.</param>
internal sealed class ActorViews(GridSize size, bool[] opaque, IReadOnlyList<ViewedActor> actors)
{
    private const int Hero = 0;
    private const int NoCell = -1;

    /// <summary>The index of the cell of every actor now.</summary>
    private readonly int[] cells = [.. actors.Select(actor => size.IndexOf(actor.Start))];

    /// <summary>The cell from which the view of every actor was calculated.</summary>
    private readonly int[] viewedFrom = [.. actors.Select(_ => NoCell)];

    /// <summary>The view of every enemy with a limited radius.</summary>
    private readonly int[][] visible = [.. actors.Select(_ => Array.Empty<int>())];

    /// <summary>For each cell the number of enemies that see it, without those that see the whole map.</summary>
    private readonly int[] watchers = actors.Count > 1 ? new int[size.CellCount] : [];

    private readonly bool anySeesWholeMap = actors.Skip(1).Any(actor => actor.SeesWholeMap);

    private IReadOnlyList<CellRun>? visibleToHero;
    private IReadOnlyList<CellRun> visibleToEnemies = [];

    /// <summary>The number of views that were calculated, for the tests.</summary>
    internal int CalculatedViews { get; private set; }

    /// <summary>The next step of the episode.</summary>
    public void Apply(ViewedStep step)
    {
        foreach (var change in step.Changes)
        {
            for (var actor = 0; actor < cells.Length; actor++)
            {
                if (actors[actor].Id == change.ObjectId)
                {
                    cells[actor] = size.IndexOf(change.To);
                }
            }
        }
    }

    /// <summary>What the hero sees now. Null: the whole map.</summary>
    public IReadOnlyList<CellRun>? GetVisibleToHero()
    {
        if (!actors[Hero].SeesWholeMap && viewedFrom[Hero] != cells[Hero])
        {
            visibleToHero = FieldOfView.ToRuns(size, Look(Hero));
        }

        return visibleToHero;
    }

    /// <summary>What the enemies see now. Null when there are none.</summary>
    public EnemyView? GetEnemyView()
    {
        if (actors.Count == 1)
        {
            return null;
        }

        var anyChanged = false;
        for (var enemy = Hero + 1; enemy < cells.Length; enemy++)
        {
            if (!actors[enemy].SeesWholeMap && viewedFrom[enemy] != cells[enemy])
            {
                Count(visible[enemy], -1);
                visible[enemy] = Look(enemy);
                Count(visible[enemy], 1);
                anyChanged = true;
            }
        }

        if (anyChanged)
        {
            visibleToEnemies = FieldOfView.ToRuns(
                size, [.. Enumerable.Range(0, watchers.Length).Where(cell => watchers[cell] > 0)]);
        }

        return new EnemyView(visibleToEnemies, anySeesWholeMap, anySeesWholeMap || watchers[cells[Hero]] > 0);
    }

    private int[] Look(int actor)
    {
        viewedFrom[actor] = cells[actor];
        CalculatedViews++;
        return FieldOfView.FindVisibleCells(size, opaque, size.PositionAt(cells[actor]), actors[actor].VisionRadius);
    }

    private void Count(int[] seen, int change)
    {
        foreach (var cell in seen)
        {
            watchers[cell] += change;
        }
    }
}
