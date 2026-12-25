using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The grid with its objects during one episode. Only the actor moves.</summary>
internal sealed class World
{
    private readonly GridSize size;
    private readonly Actor actor;
    private readonly Exit exit;
    private readonly int visionRadius;

    // Per cell, everything except the actor. Never changed after the constructor: all observations share them, and one can be
    // read for the first time much later.
    private readonly bool[] closed;
    private readonly bool[] opaque;
    private readonly VisibleCell[] cells;

    /// <param name="state">A state that is known to be valid.</param>
    /// <param name="visionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
    public World(WorldState state, int visionRadius)
    {
        this.visionRadius = visionRadius;
        size = new GridSize(state.Width, state.Height);
        var objects = state.Objects.Select(GridObject.Create).ToArray();
        actor = objects.OfType<Actor>().Single();
        exit = objects.OfType<Exit>().Single();
        closed = new bool[size.CellCount];
        opaque = FieldOfView.FindOpaqueCells(size, objects.Where(item => item != actor));
        cells = new VisibleCell[size.CellCount];
        for (var index = 0; index < cells.Length; index++)
        {
            cells[index] = new VisibleCell(size.PositionAt(index), []);
        }

        foreach (var item in objects.Where(item => item != actor))
        {
            var index = size.IndexOf(item.Position);
            closed[index] |= !item.Passable;
            cells[index] = WithObject(cells[index], item);
        }

        // The path has both of its ends.
        ShortestPath = PathSearch.FindPath(size, closed, actor.Position, exit.Position, Movement.All)!.Count - 1;
    }

    public ActorId ActorId => new(actor.Id);

    /// <summary>The smallest number of steps from the first cell of the actor to the exit.</summary>
    public int ShortestPath { get; }

    public bool ActorIsOnExit => actor.Position == exit.Position;

    /// <summary>Moves the actor one cell. Returns false, and changes nothing, when it cannot enter the target cell.</summary>
    public bool TryMoveActor(ActorAction move, out ObjectMove change)
    {
        var target = Movement.Target(actor.Position, move);
        if (!size.Contains(target) || closed[size.IndexOf(target)])
        {
            change = default;
            return false;
        }

        actor.MoveTo(target);
        change = new ObjectMove(actor.Id, target);
        return true;
    }

    public Observation Observe(int stepsLeftInTurn, StepResult? previousResult) =>
        new(
            ActorId,
            actor.Position,
            stepsLeftInTurn,
            previousResult,
            size.Width,
            size.Height,
            new VisibleCells(size, cells, opaque, WithObject(cells[size.IndexOf(actor.Position)], actor), visionRadius));

    private static VisibleCell WithObject(VisibleCell cell, GridObject item) =>
        cell with { Objects = [.. cell.Objects, item.ToVisibleObject()] };
}
