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

    private readonly GridSize size;

    /// <summary>The same after every step: only actors move, and they can be seen through.</summary>
    private readonly bool[] opaque;

    /// <summary>The hero first, then the enemies in the order of their ids.</summary>
    private readonly ViewedActor[] actors;

    /// <summary>By object id: the index in the list of objects. Never changes.</summary>
    private readonly Dictionary<int, int> objectIndexes;

    /// <summary>By object id: where it is after the last step. Only for the writer.</summary>
    private readonly Dictionary<int, Position> positions;

    /// <summary>Protects the fields below. Held only for a moment.</summary>
    private readonly Lock gate = new();

    /// <summary>
    /// What is before <see cref="count"/> never changes, also when a longer array takes the place of this one. Without what
    /// the actors see: it is calculated only for the steps that somebody reads.
    /// </summary>
    private ViewedStep[] steps = new ViewedStep[FirstCapacity];

    private int count;

    /// <summary>The numbers of the steps of the hero, kept like <see cref="steps"/>.</summary>
    private int[] heroSteps = new int[FirstCapacity];

    private int heroCount;

    /// <param name="initialState">A valid one.</param>
    /// <param name="visionRadius">Of the hero, see <see cref="EpisodeSetup.VisionRadius"/>.</param>
    /// <param name="enemyVisionRadius">Of every enemy, in the same way. Has no effect without enemies.</param>
    public ViewedEpisode(WorldState initialState, int visionRadius, int enemyVisionRadius)
    {
        InitialState = initialState;
        size = new GridSize(initialState.Width, initialState.Height);
        opaque = FieldOfView.FindOpaqueCells(size, initialState.Objects.Select(GridObject.Create));
        objectIndexes = initialState.Objects
            .Select((item, index) => (item.Id, index))
            .ToDictionary(item => item.Id, item => item.index);
        positions = initialState.Objects.ToDictionary(item => item.Id, item => item.Position);
        var hero = initialState.Objects.First(item => item.Kind == GridObjectKind.Actor);
        actors =
        [
            new ViewedActor(hero.Id, hero.Position, visionRadius),
            .. initialState.Objects.Where(item => item.Kind == GridObjectKind.Enemy)
                .OrderBy(enemy => enemy.Id)
                .Select(enemy => new ViewedActor(enemy.Id, enemy.Position, enemyVisionRadius)),
        ];
        if (!actors[0].SeesWholeMap)
        {
            Explored = new ExploredCells(size, opaque, actors[0]);
        }
    }

    public WorldState InitialState { get; }

    /// <summary>Null when the hero sees the whole map. It has a lock of its own, which <see cref="Append"/> never takes.</summary>
    internal ExploredCells? Explored { get; }

    /// <summary>The number of steps of all actors that exist now.</summary>
    public int Total => GetExisting().Steps.Length;

    /// <summary>The number of steps that exist now, both from the same moment.</summary>
    public (int All, int OfHero) Counts
    {
        get
        {
            var existing = GetExisting();
            return (existing.Steps.Length, existing.OfHero.Length);
        }
    }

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
            NewlySeen: null,
            EnemyView: null);
        foreach (var change in step.Changes)
        {
            positions[change.ObjectId] = change.Position;
        }

        var target = GetWithRoom(steps, count);
        target[count] = viewed;
        var isOfHero = step.ActorId.Value == actors[0].Id;
        var heroTarget = isOfHero ? GetWithRoom(heroSteps, heroCount) : heroSteps;
        if (isOfHero)
        {
            heroTarget[heroCount] = step.Number;
        }

        lock (gate)
        {
            steps = target;
            count++;
            heroSteps = heroTarget;
            heroCount += isOfHero ? 1 : 0;
        }
    }

    /// <summary>Those of the asked steps that exist.</summary>
    public StepPage GetSteps(StepRange range)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(range.From, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(range.Before ?? 1, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(range.Take, 1);
        var (existing, ofHero) = GetExisting();
        var numbers = FindNumbers(range, existing.Length, ofHero.Span);
        if (numbers.Length == 0)
        {
            return new StepPage([], existing.Length);
        }

        var (first, last) = (numbers[0], numbers[^1]);
        var newlySeen = Explored?.GetNewlySeen(existing.Span, first, last - first + 1);
        var views = new ActorViews(size, opaque, actors);
        var page = new List<ViewedStep>(numbers.Length);
        foreach (var step in existing.Span[..last])
        {
            views.Apply(step);
            if (step.Number == numbers[page.Count])
            {
                page.Add(step with
                {
                    Visible = views.GetVisibleToHero(),
                    NewlySeen = newlySeen?[step.Number - first],
                    EnemyView = views.GetEnemyView(),
                });
            }
        }

        return new StepPage(page.AsReadOnly(), existing.Length);
    }

    /// <summary>
    /// The state after a step with what the actors see in it and the hero has seen up to it, null when this step does not exist
    /// (yet).
    /// </summary>
    /// <param name="step">0 for the initial state.</param>
    public ViewedState? FindStateAfter(int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        var existing = GetExisting().Steps;
        if (step > existing.Length)
        {
            return null;
        }

        GridObjectState[] objects = [.. InitialState.Objects];
        var views = new ActorViews(size, opaque, actors);
        foreach (var viewed in existing.Span[..step])
        {
            views.Apply(viewed);
            foreach (var change in viewed.Changes)
            {
                var index = objectIndexes[change.ObjectId];
                objects[index] = objects[index] with { Position = change.To };
            }
        }

        return new ViewedState(
            InitialState with { Objects = Array.AsReadOnly(objects) },
            views.GetVisibleToHero(),
            Explored?.GetExplored(existing.Span, step),
            views.GetEnemyView());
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

    /// <summary>The numbers of the asked steps, in ascending order.</summary>
    /// <param name="range">Which ones.</param>
    /// <param name="total">The number of steps of all actors.</param>
    /// <param name="ofHero">The numbers of the steps of the hero.</param>
    private static int[] FindNumbers(StepRange range, int total, ReadOnlySpan<int> ofHero)
    {
        var length = range.OnlyHero ? ofHero.Length : total;
        var number = range.Before ?? range.From;
        var place = range.OnlyHero ? ofHero.BinarySearch(number) : Math.Min(number - 1, total);

        // A number that is not there: the complement of the place of the next one.
        place = place < 0 ? ~place : place;
        var (start, end) = range.Before is null
            ? (place, place + Math.Min(range.Take, length - place))
            : (place - Math.Min(range.Take, place), place);
        return range.OnlyHero ? ofHero[start..end].ToArray() : [.. Enumerable.Range(start + 1, end - start)];
    }

    /// <summary>The same array, or a longer copy when all its places are taken.</summary>
    private static T[] GetWithRoom<T>(T[] items, int taken)
    {
        if (taken < items.Length)
        {
            return items;
        }

        var longer = new T[taken * 2];
        items.CopyTo(longer, 0);
        return longer;
    }

    private (ReadOnlyMemory<ViewedStep> Steps, ReadOnlyMemory<int> OfHero) GetExisting()
    {
        lock (gate)
        {
            return (steps.AsMemory(0, count), heroSteps.AsMemory(0, heroCount));
        }
    }
}
