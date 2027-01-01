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

    /// <summary>The place of the hero among the actors.</summary>
    private const int Hero = 0;

    private readonly GridSize size;

    /// <summary>The same after every step: only actors move, and they can be seen through.</summary>
    private readonly bool[] opaque;

    /// <summary>The hero first, then the enemies in the order of their ids.</summary>
    private readonly ViewedActor[] actors;

    /// <summary>The same for who reads. Never changes.</summary>
    private readonly IReadOnlyList<EpisodeActor> actorList;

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

    /// <summary>By the place in <see cref="actors"/>: the numbers of the steps of this actor, each kept like <see cref="steps"/>.</summary>
    private readonly int[][] stepsOfActors;

    private readonly int[] countsOfActors;

    /// <param name="initialState">A valid one.</param>
    /// <param name="visionRadius">Of the hero, see <see cref="EpisodeSetup.VisionRadius"/>.</param>
    /// <param name="enemyVisionRadius">Of every enemy, in the same way. Has no effect without enemies.</param>
    /// <param name="brain">Of the hero.</param>
    /// <param name="enemyBrain">Of every enemy. Has no effect without enemies.</param>
    public ViewedEpisode(
        WorldState initialState, int visionRadius, int enemyVisionRadius, BrainKind brain, BrainKind enemyBrain)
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
        actorList = Array.AsReadOnly(
        [
            .. actors.Select((actor, place) => place == Hero
                ? new EpisodeActor(new ActorId(actor.Id), ActorSide.Hero, Number: null, brain == BrainKind.TrainedModel)
                : new EpisodeActor(new ActorId(actor.Id), ActorSide.Enemy, place, enemyBrain == BrainKind.TrainedModel)),
        ]);
        stepsOfActors = [.. actors.Select(_ => Array.Empty<int>())];
        countsOfActors = new int[actors.Length];
        if (!actors[Hero].SeesWholeMap)
        {
            Explored = new ExploredCells(size, opaque, actors[Hero]);
        }
    }

    public WorldState InitialState { get; }

    /// <summary>Null when the hero sees the whole map. It has a lock of its own, which <see cref="Append"/> never takes.</summary>
    internal ExploredCells? Explored { get; }

    /// <summary>The number of steps of all actors that exist now.</summary>
    public int Total => GetExisting(Hero).Steps.Length;

    /// <summary>The number of steps that exist now, both from the same moment.</summary>
    public (int All, int OfHero) Counts
    {
        get
        {
            var existing = GetExisting(Hero);
            return (existing.Steps.Length, existing.OfActor.Length);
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
            EnemyView: null,
            step.Probabilities);
        foreach (var change in step.Changes)
        {
            positions[change.ObjectId] = change.Position;
        }

        var target = GetWithRoom(steps, count);
        target[count] = viewed;
        var actor = FindPlace(step.ActorId);

        // A damaged recording can have a step of something else. It counts for no actor.
        int[] ofActor = [];
        if (actor >= 0)
        {
            ofActor = GetWithRoom(stepsOfActors[actor], countsOfActors[actor]);
            ofActor[countsOfActors[actor]] = step.Number;
        }

        lock (gate)
        {
            steps = target;
            count++;
            if (actor >= 0)
            {
                stepsOfActors[actor] = ofActor;
                countsOfActors[actor]++;
            }
        }
    }

    /// <summary>Those of the asked steps that exist.</summary>
    /// <exception cref="InvalidEpisodeSetupException"><see cref="StepRange.Actor"/> is no actor of the episode.</exception>
    public StepPage GetSteps(StepRange range)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(range.From, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(range.Before ?? 1, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(range.Take, 1);
        var (existing, ofActor) = GetExisting(range.Actor is { } actor ? GetPlace(actor) : Hero);
        var numbers = range.Actor is null
            ? FindNumbers(range, existing.Length)
            : FindNumbers(range, ofActor.Span);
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
        var existing = GetExisting(Hero).Steps;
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
            views.GetEnemyView(),
            actorList);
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

    /// <summary>The numbers of the asked steps among those of all actors, in ascending order.</summary>
    /// <param name="range">Which ones.</param>
    /// <param name="total">The number of steps of all actors.</param>
    private static int[] FindNumbers(StepRange range, int total)
    {
        var (start, length) = FindPart(range, Math.Min((range.Before ?? range.From) - 1, total), total);
        return [.. Enumerable.Range(start + 1, length)];
    }

    /// <summary>The same among the steps of one actor.</summary>
    /// <param name="range">Which ones.</param>
    /// <param name="ofActor">The numbers of all its steps.</param>
    private static int[] FindNumbers(StepRange range, ReadOnlySpan<int> ofActor)
    {
        var place = ofActor.BinarySearch(range.Before ?? range.From);

        // A number that is not there: the complement of the place of the next one.
        var (start, length) = FindPart(range, place < 0 ? ~place : place, ofActor.Length);
        return ofActor.Slice(start, length).ToArray();
    }

    /// <param name="range">Which steps.</param>
    /// <param name="place">Of the first step from the asked number on, among <paramref name="total"/> steps.</param>
    /// <param name="total">The number of steps to choose from.</param>
    private static (int Start, int Length) FindPart(StepRange range, int place, int total)
    {
        var length = Math.Min(range.Take, range.Before is null ? total - place : place);
        return (range.Before is null ? place : place - length, length);
    }

    /// <summary>The same array, or a longer copy when all its places are taken.</summary>
    private static T[] GetWithRoom<T>(T[] items, int taken)
    {
        if (taken < items.Length)
        {
            return items;
        }

        var longer = new T[Math.Max(FirstCapacity, taken * 2)];
        items.CopyTo(longer, 0);
        return longer;
    }

    /// <summary>The place in <see cref="actors"/>, -1 when it is none of them.</summary>
    private int FindPlace(ActorId id) =>
        id == StepRange.Hero ? Hero : Array.FindIndex(actors, actor => actor.Id == id.Value);

    private int GetPlace(ActorId id) => FindPlace(id) is >= 0 and var place
        ? place
        : throw new InvalidEpisodeSetupException(
            nameof(StepRange.Actor), $"{nameof(StepRange.Actor)} is {id.Value}, which is no actor of this episode.");

    /// <summary>All steps and the numbers of those of one actor, both from the same moment.</summary>
    /// <param name="actor">Its place in <see cref="actors"/>.</param>
    private (ReadOnlyMemory<ViewedStep> Steps, ReadOnlyMemory<int> OfActor) GetExisting(int actor)
    {
        lock (gate)
        {
            return (steps.AsMemory(0, count), stepsOfActors[actor].AsMemory(0, countsOfActors[actor]));
        }
    }
}
