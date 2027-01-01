using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0014, AC-2, AC-6 and AC-7: over many maps and with the pictures of spec 0009.</summary>
[TestClass]
public sealed class EnemyMapsAndSightTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>
    /// Every size from the smallest to the largest map. The cells with a way to the hero are found by joining neighbours to
    /// groups, not by a search from the hero.
    /// </summary>
    [TestMethod]
    [DataRow(2, 1)]
    [DataRow(2, 2)]
    [DataRow(2, 100)]
    [DataRow(150, 1)]
    [DataRow(7, 5)]
    [DataRow(10, 10)]
    [DataRow(40, 25)]
    [DataRow(100, 100)]
    [DataRow(150, 100)]
    public void PlacesOfTheEnemiesAreRightOnEverySize(int width, int height)
    {
        var fewer = 0;
        foreach (var share in new[] { 0, 20, 50 })
        {
            foreach (var distance in new[] { 1, 5, 100 })
            {
                for (var seed = 1; seed <= (width * height > 1000 ? 5 : 40); seed++)
                {
                    var name = $"{share}%, distance {distance}, seed {seed}";
                    var state = MapGenerator.Generate(
                        new MapSettings
                        {
                            Width = width, Height = height, BlockSharePercent = share, EnemyCount = 50, EnemyDistance = distance,
                        },
                        seed);
                    var hero = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
                    Position[] enemies =
                        [.. state.Objects.Where(item => item.Kind == GridObjectKind.Enemy).Select(item => item.Position)];
                    var candidates = FindGroupOf(hero, state)
                        .Where(cell => cell != hero && Math.Max(Math.Abs(cell.X - hero.X), Math.Abs(cell.Y - hero.Y)) >= distance)
                        .ToHashSet();

                    Assert.HasCount(Math.Min(50, candidates.Count), enemies, name);
                    Assert.HasCount(enemies.Length, enemies.ToHashSet(), name);
                    Assert.IsTrue(enemies.All(candidates.Contains), name);
                    fewer += enemies.Length < 50 ? 1 : 0;
                }
            }
        }

        TestContext.WriteLine($"{fewer} maps have fewer enemies than set");
    }

    /// <summary>
    /// The enemies stand on the targets of the pictures. The exit, which the pictures do not have, lies in some other free cell:
    /// it can be seen through. Once the hero looks at the enemies, and once an enemy at the hero.
    /// </summary>
    [TestMethod]
    public async Task EnemiesSeeAndAreSeenAsInThePictures()
    {
        var (asTarget, asObserver, hidden) = (0, 0, 0);
        foreach (var vision in VisionCases.All)
        {
            var visible = vision.Visible.ToHashSet();
            if (CreateState(vision, vision.Actor, vision.Targets) is { } seen)
            {
                var observations = await ObserveAsync(seen, vision.Radius, 1 + vision.Targets.Count);
                Assert.AreSequenceEqual(vision.Visible, observations[0].VisibleCells.Select(cell => cell.Position), vision.Name);
                AssertActors(observations[0], vision.Name, [vision.Actor, .. vision.Targets.Where(visible.Contains)]);
                asTarget++;
            }

            foreach (var target in vision.Targets)
            {
                if (CreateState(vision, target, [vision.Actor]) is { } looking)
                {
                    var observation = (await ObserveAsync(looking, vision.Radius, 2))[1];
                    Assert.AreSequenceEqual(vision.Visible, observation.VisibleCells.Select(cell => cell.Position), vision.Name);
                    AssertActors(observation, vision.Name, [vision.Actor, .. visible.Contains(target) ? [target] : Array.Empty<Position>()]);
                    asObserver++;
                    hidden += visible.Contains(target) ? 0 : 1;
                }
            }
        }

        TestContext.WriteLine($"{asTarget} pictures with enemies as targets, {asObserver} with one that looks, {hidden} times it does not see the hero");
        Assert.IsGreaterThan(100, asTarget);
        Assert.IsGreaterThan(100, asObserver);
        Assert.IsGreaterThan(20, hidden);

        static void AssertActors(Observation observation, string name, Position[] expected) => Assert.IsTrue(
            expected.ToHashSet().SetEquals(
                observation.VisibleCells.Where(cell => cell.Objects.Any(item => item.Id is not null)).Select(cell => cell.Position)),
            name);
    }

    /// <summary>
    /// What an actor that sees the whole map gets before a step is the initial state with the changes of the steps before it, and
    /// so is the state of the player.
    /// </summary>
    [TestMethod]
    public async Task NumbersAndChangesOfTheStepsGiveEveryState()
    {
        var outcomes = new Dictionary<EpisodeOutcome, int>();
        for (var seed = 1; seed <= 150; seed++)
        {
            var random = new Random(seed);
            var listener = new RecordingListener();
            var observed = new List<string>();
            var result = await Episodes.RunAsync(
                new DelegateDecisionService(observation =>
                {
                    observed.Add(string.Join("; ", observation.VisibleCells
                        .SelectMany(cell => cell.Objects, (cell, item) => (cell.Position, item.Id))
                        .Where(item => item.Id is not null)
                        .OrderBy(item => item.Id!.Value.Value)
                        .Select(item => $"{item.Id!.Value.Value} {item.Position}")));
                    return new([new ActorDecision(observation.ActorId, (ActorAction)random.Next(1, 10))]);
                }),
                new EpisodeSetup
                {
                    Seed = seed,
                    Map = new MapSettings { Width = 8, Height = 6, EnemyCount = 1 + (seed % 5), EnemyDistance = 2 },
                    MaxTurns = 25,
                    ActorSpeed = 1 + (seed % 4),
                    VisionRadius = EpisodeLimits.WholeMapVision,
                    Enemies = new EnemySettings { Speed = 1 + (seed % 3), VisionRadius = EpisodeLimits.WholeMapVision },
                },
                listener,
                TestContext.CancellationToken);

            outcomes[result.Outcome] = outcomes.GetValueOrDefault(result.Outcome) + 1;
            var state = listener.InitialStates.Single();
            var viewed = new ViewedEpisode(state, EpisodeLimits.WholeMapVision, EpisodeLimits.WholeMapVision, BrainKind.Random, BrainKind.Random);
            listener.Steps.ForEach(viewed.Append);
            Assert.AreSequenceEqual(Enumerable.Range(1, result.AllSteps), listener.Steps.Select(step => step.Number));
            Assert.AreEqual((result.AllSteps, result.Steps),
                (viewed.Total, listener.Steps.Count(step => step.ActorId.Value == 1)));
            foreach (var (index, step) in listener.Steps.Index())
            {
                Assert.AreEqual(observed[index], DescribeActors(state), $"Seed {seed}, before step {step.Number}");
                Assert.AreEqual(TextWorld.Describe(state), TextWorld.Describe(viewed.FindStateAfter(index)!.State));
                state = TextWorld.Apply(state, step);
            }

            Assert.AreEqual(TextWorld.Describe(state), TextWorld.Describe(viewed.FindStateAfter(result.AllSteps)!.State));
            Assert.IsNull(viewed.FindStateAfter(result.AllSteps + 1));
            var hero = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
            Assert.AreEqual(
                result.CaughtBy?.Value,
                state.Objects.SingleOrDefault(item => item.Kind == GridObjectKind.Enemy && item.Position == hero) is { Id: > 0 } catcher ? catcher.Id : null);
        }

        TestContext.WriteLine(string.Join(", ", outcomes));
        Assert.HasCount(3, outcomes);

        static string DescribeActors(WorldState state) => string.Join("; ", state.Objects
            .Where(item => item.Kind is GridObjectKind.Actor or GridObjectKind.Enemy)
            .OrderBy(item => item.Id)
            .Select(item => $"{item.Id} {item.Position}"));
    }

    /// <summary>All cells without a block and without the exit that hang together with the cell of the hero.</summary>
    private static List<Position> FindGroupOf(Position hero, WorldState state)
    {
        var closed = state.Objects.Where(item => item.Kind is GridObjectKind.Block or GridObjectKind.Exit)
            .Select(item => (item.Position.Y * state.Width) + item.Position.X).ToHashSet();
        var parents = Enumerable.Range(0, state.Width * state.Height).ToArray();
        foreach (var cell in parents.Where(cell => !closed.Contains(cell)).ToArray())
        {
            var (y, x) = Math.DivRem(cell, state.Width);
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 1), (0, 1), (1, 1) })
            {
                var other = ((y + dy) * state.Width) + x + dx;
                if (x + dx >= 0 && x + dx < state.Width && y + dy < state.Height && !closed.Contains(other))
                {
                    parents[FindRoot(cell)] = FindRoot(other);
                }
            }
        }

        var root = FindRoot((hero.Y * state.Width) + hero.X);
        return
        [
            .. Enumerable.Range(0, parents.Length).Where(cell => !closed.Contains(cell) && FindRoot(cell) == root)
                .Select(cell => new Position(cell % state.Width, cell / state.Width)),
        ];

        int FindRoot(int cell)
        {
            while (parents[cell] != cell)
            {
                cell = parents[cell] = parents[parents[cell]];
            }

            return cell;
        }
    }

    /// <summary>Null when no free cell is left for the exit, to which the hero must have a way.</summary>
    private static WorldState? CreateState(VisionCase vision, Position hero, IReadOnlyList<Position> enemies)
    {
        var objects = new List<GridObjectState> { new(GridObjectKind.Actor, 1, hero) };
        objects.AddRange(enemies.Select((cell, index) => new GridObjectState(GridObjectKind.Enemy, 10 + index, cell)));
        objects.AddRange(vision.Blocks.Select((cell, index) => new GridObjectState(GridObjectKind.Block, 1000 + index, cell)));
        var withoutExit = new WorldState(vision.Width, vision.Height, objects);
        Position? exit = vision.Width < 2
            ? null
            : FindGroupOf(hero, withoutExit).Except([hero, .. enemies]).Cast<Position?>().LastOrDefault();
        return exit is { } cell
            ? withoutExit with { Objects = [.. objects, new(GridObjectKind.Exit, 2, cell)] }
            : null;
    }

    /// <summary>One turn in which everybody stays.</summary>
    private async Task<List<Observation>> ObserveAsync(WorldState state, int radius, int actors)
    {
        var decisions = new ScriptedDecisionService([.. Enumerable.Repeat(ActorAction.Stay, actors)]);
        await Episodes.RunAsync(
            decisions,
            new EpisodeSetup
            {
                Seed = 1, InitialState = state, MaxTurns = 1, VisionRadius = radius, Enemies = new() { VisionRadius = radius },
            },
            new RecordingListener(),
            TestContext.CancellationToken);
        Assert.HasCount(actors, decisions.Observations);
        return decisions.Observations;
    }
}
