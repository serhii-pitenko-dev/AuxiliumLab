using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The initial state and the steps of an episode, for viewing. One thread at a time adds steps, while any number of others
/// read: a reader sees the steps that were there when it asked.
/// </summary>
internal sealed class ViewedEpisode
{
    private const int FirstCapacity = 64;

    private readonly int visionRadius;

    private readonly GridSize size;

    /// <summary>The same after every step: only actors move, and they can be seen through.</summary>
    private readonly bool[] opaque;

    /// <summary>By object id: the index in the list of objects. Never changes.</summary>
    private readonly Dictionary<int, int> objectIndexes;

    /// <summary>By object id: where it is after the last step. Only for the writer.</summary>
    private readonly Dictionary<int, Position> positions;

    /// <summary>Protects the two fields below. Held only for a moment.</summary>
    private readonly Lock gate = new();

    /// <summary>
    /// What is before <see cref="count"/> never changes, also when a longer array takes the place of this one. Without the
    /// visible and the newly seen cells: they are calculated only for the steps that somebody reads.
    /// </summary>
    private ViewedStep[] steps = new ViewedStep[FirstCapacity];

    private int count;

    /// <param name="initialState">A valid one.</param>
    /// <param name="visionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
    public ViewedEpisode(WorldState initialState, int visionRadius)
    {
        InitialState = initialState;
        this.visionRadius = visionRadius;
        size = new GridSize(initialState.Width, initialState.Height);
        opaque = FieldOfView.FindOpaqueCells(size, initialState.Objects.Select(GridObject.Create));
        objectIndexes = initialState.Objects
            .Select((item, index) => (item.Id, index))
            .ToDictionary(item => item.Id, item => item.index);
        positions = initialState.Objects.ToDictionary(item => item.Id, item => item.Position);
        if (visionRadius != EpisodeLimits.WholeMapVision)
        {
            var actor = initialState.Objects.First(item => item.Kind == GridObjectKind.Actor);
            Explored = new ExploredCells(size, opaque, actor.Position, visionRadius);
        }
    }

    public WorldState InitialState { get; }

    /// <summary>Null when the actor sees the whole map. It has a lock of its own, which <see cref="Append"/> never takes.</summary>
    internal ExploredCells? Explored { get; }

    /// <summary>The number of steps that exist now.</summary>
    public int Total => GetExisting().Length;

    /// <summary>Adds the next step of the episode.</summary>
    /// <exception cref="InvalidOperationException">The step does not follow the last one.</exception>
    public void Append(EpisodeStep step)
    {
        // Only this thread changes the fields, so it can read them without the lock.
        if (step.Number != count + 1)
        {
            throw new InvalidOperationException($"Step {step.Number} was added after step {count}.");
        }

        var viewed = new ViewedStep(
            step.Number,
            step.Turn,
            step.ActorId,
            positions[step.ActorId.Value],
            step.Action,
            step.Result,
            [.. step.Changes.Select(change => new ObjectShift(change.ObjectId, positions[change.ObjectId], change.Position))],
            Visible: null,
            NewlySeen: null);
        foreach (var change in step.Changes)
        {
            positions[change.ObjectId] = change.Position;
        }

        var target = steps;
        if (count == target.Length)
        {
            target = new ViewedStep[count * 2];
            steps.CopyTo(target, 0);
        }

        target[count] = viewed;
        lock (gate)
        {
            steps = target;
            count++;
        }
    }

    /// <summary>Those of the steps <paramref name="from"/> to <paramref name="from"/> + <paramref name="take"/> - 1 that exist.</summary>
    /// <param name="from">At least 1.</param>
    /// <param name="take">At least 1.</param>
    public StepPage GetSteps(int from, int take)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(from, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        var existing = GetExisting();
        var skipped = Math.Min(from - 1, existing.Length);
        var page = existing.Slice(skipped, Math.Min(take, existing.Length - skipped)).ToArray();
        var newlySeen = page.Length == 0 ? null : Explored?.GetNewlySeen(existing.Span, skipped + 1, page.Length);
        return new StepPage(
            [
                .. page.Select((step, index) => step with
                {
                    Visible = FindVisible(GetActorCellAfter(step)),
                    NewlySeen = newlySeen?[index],
                }),
            ],
            existing.Length);
    }

    /// <summary>The state after a step with what the actor sees in it and has seen up to it, null when this step does not exist (yet).</summary>
    /// <param name="step">0 for the initial state.</param>
    public ViewedState? FindStateAfter(int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        var existing = GetExisting();
        if (step > existing.Length)
        {
            return null;
        }

        GridObjectState[] objects = [.. InitialState.Objects];
        foreach (var viewed in existing.Span[..step])
        {
            foreach (var change in viewed.Changes)
            {
                var index = objectIndexes[change.ObjectId];
                objects[index] = objects[index] with { Position = change.To };
            }
        }

        var actor = Array.Find(objects, item => item.Kind == GridObjectKind.Actor);
        return new ViewedState(
            InitialState with { Objects = Array.AsReadOnly(objects) },
            FindVisible(actor.Position),
            Explored?.GetExplored(existing.Span, step));
    }

    /// <summary>The cell after the step of the actor that made it.</summary>
    internal static Position GetActorCellAfter(ViewedStep step)
    {
        var position = step.ActorPosition;
        foreach (var change in step.Changes)
        {
            if (change.ObjectId == step.ActorId.Value)
            {
                position = change.To;
            }
        }

        return position;
    }

    /// <summary>What an actor in this cell sees. Null: the whole map.</summary>
    private IReadOnlyList<CellRun>? FindVisible(Position actor) => visionRadius == EpisodeLimits.WholeMapVision
        ? null
        : FieldOfView.ToRuns(size, FieldOfView.FindVisibleCells(size, opaque, actor, visionRadius));

    private ReadOnlyMemory<ViewedStep> GetExisting()
    {
        lock (gate)
        {
            return steps.AsMemory(0, count);
        }
    }
}
