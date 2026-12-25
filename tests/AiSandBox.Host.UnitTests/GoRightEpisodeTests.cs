using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>Spec 0012, AC-4 and AC-5: what the GoRight brain knows, and its side. AC-13 is in the integration tests.</summary>
[TestClass]
public sealed class GoRightEpisodeTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>The second world has other blocks and another exit in cells that are not visible at the start.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(5)]
    public async Task DecisionsAreEqualWhileTheObservationsAre(int radius)
    {
        await using var game = new Game();
        var (pairs, later) = (0, 0);
        for (var seed = 1; seed <= 300; seed++)
        {
            var map = new MapSettings { Width = 4 + (seed % 9), Height = 3 + (seed % 7), BlockSharePercent = seed % 41 };
            var one = await game.PlayAsync(new EpisodeSetup { Seed = seed, Map = map, VisionRadius = radius });
            if (ChangeHiddenCells(one, seed) is not { } changed)
            {
                continue;
            }

            var other = await game.PlayAsync(new EpisodeSetup { Seed = seed, InitialState = changed, VisionRadius = radius });

            // A free cell behind a corner can be hidden where a block would be visible. Then the first observations differ.
            var equal = one.Observations.Zip(other.Observations).TakeWhile(pair => pair.First == pair.Second).Count();
            if (equal == 0)
            {
                continue;
            }

            Assert.AreSequenceEqual(one.Actions.Take(equal), other.Actions.Take(equal), $"Seed {seed}, radius {radius}");
            pairs++;
            later += equal > 1 ? 1 : 0;
        }

        // The pairs say something: there are many, and the worlds often look the same for more than one decision.
        Assert.IsGreaterThan(100, pairs);
        Assert.IsGreaterThan(20, later);
        TestContext.WriteLine($"Radius {radius}: {pairs} pairs, {later} equal for longer than one decision");
    }

    [TestMethod]
    public async Task ExitThatIsNotVisibleDoesNotChangeTheFirstAction()
    {
        await using var game = new Game();

        var near = await game.PlayAsync(OpenMap(new Position(1, 0)));
        var far = await game.PlayAsync(OpenMap(new Position(4, 1)));

        Assert.AreEqual((ActorAction.Right, ActorAction.Right), (near.Actions[0], far.Actions[0]));
        Assert.AreEqual((EpisodeOutcome.ExitReached, 1), (near.Result.Outcome, near.Result.Steps));
        Assert.IsGreaterThan(1, far.Result.Steps);

        static EpisodeSetup OpenMap(Position exit) => new()
        {
            Seed = 1,
            VisionRadius = 0,
            InitialState = new WorldState(
                5, 2, [new(GridObjectKind.Actor, 1, new Position(0, 0)), new(GridObjectKind.Exit, 2, exit)]),
        };
    }

    [TestMethod]
    public async Task SeedGivesTheSide()
    {
        await using var game = new Game();
        var sides = new List<bool>();
        for (var seed = 1; seed <= 10_000; seed++)
        {
            sides.Add(await GoesUpAsync(game, seed));
        }

        Assert.AreSequenceEqual([false, true, false, false, false, false, true, true], sides.Take(8));
        Assert.AreEqual(4952, sides.Count(goesUp => goesUp));
    }

    [TestMethod]
    public async Task SameSetupGivesTheSameEpisodeAlsoNextToOthers()
    {
        await using var game = new Game();
        EpisodeSetup[] setups =
        [
            .. Enumerable.Range(1, 60).Select(seed => new EpisodeSetup
            {
                Seed = seed * 7919L,
                Map = new MapSettings { Width = 15, Height = 12, BlockSharePercent = 30 },
                VisionRadius = seed % 4,
            }),
        ];
        var expected = new List<string>();
        foreach (var setup in setups)
        {
            expected.Add((await game.PlayAsync(setup)).Text);
        }

        // Every episode twice, all at the same time.
        var parallel = await Task.WhenAll(setups.Concat(setups)
            .Select(setup => Task.Run(() => game.PlayAsync(setup), TestContext.CancellationToken)));

        Assert.AreSequenceEqual(expected.Concat(expected), parallel.Select(played => played.Text));
        Assert.HasCount(setups.Length, expected.Distinct());
    }

    /// <summary>The second step of case B-05 is <i>up-right</i> or <i>down-right</i>.</summary>
    private static async Task<bool> GoesUpAsync(Game game, long seed)
    {
        var map = BrainCases.All.Single(item => item.Name.StartsWith("B-05 ", StringComparison.Ordinal));
        var played = await game.PlayAsync(
            new EpisodeSetup { Seed = seed, InitialState = map.State, VisionRadius = map.Radius });
        return played.Actions[1] switch
        {
            ActorAction.UpRight => true,
            ActorAction.DownRight => false,
            var action => throw new AssertFailedException($"Seed {seed}: the second step is {action}."),
        };
    }

    /// <summary>
    /// The same world with some hidden cells changed: free ones get a block or lose it, and the exit moves when it is
    /// hidden. Null: no cell can be changed, or the result has no way to the exit.
    /// </summary>
    private static WorldState? ChangeHiddenCells(Played played, int seed)
    {
        var state = played.InitialState;
        var random = new Pcg32((ulong)seed, 77);
        var hidden = Enumerable.Range(0, state.Width * state.Height)
            .Select(cell => new Position(cell % state.Width, cell / state.Width))
            .Except(played.VisibleAtStart)
            .ToList();
        var actor = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
        var exit = state.Objects.Single(item => item.Kind == GridObjectKind.Exit).Position;
        var blocks = state.Objects.Where(item => item.Kind == GridObjectKind.Block).Select(item => item.Position).ToHashSet();
        if (hidden.Contains(exit))
        {
            exit = hidden[(int)random.Next((uint)hidden.Count)];
            blocks.Remove(exit);
        }

        foreach (var cell in hidden.Where(cell => cell != exit && random.Next(4) == 0))
        {
            if (!blocks.Remove(cell))
            {
                blocks.Add(cell);
            }
        }

        var changed = new WorldState(state.Width, state.Height,
        [
            new(GridObjectKind.Actor, 1, actor), new(GridObjectKind.Exit, 2, exit),
            .. blocks.Select((cell, index) => new GridObjectState(GridObjectKind.Block, 3 + index, cell)),
        ]);
        return hidden.Count > 0 && GridPaths.FindShortestPath(changed) != GridPaths.NoWay ? changed : null;
    }

    /// <summary>An episode as the brain sees it.</summary>
    /// <param name="Observations">Everything of each one, as text.</param>
    private sealed record Played(
        WorldState InitialState,
        Position[] VisibleAtStart,
        List<string> Observations,
        List<ActorAction> Actions,
        EpisodeResult Result)
    {
        public string Text =>
            $"{string.Join('\n', InitialState.Objects)}\n{string.Join('\n', Observations.Zip(Actions))}\n{Result}";
    }

    /// <summary>Host's own registration with the real brain. What the brain gets and decides is noted.</summary>
    private sealed class Game : IAsyncDisposable
    {
        private readonly HostFactory factory = new();
        private readonly IDecisionService brain;
        private readonly Func<IDecisionService, IEpisodeRunner> createRunner;

        public Game()
        {
            var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
            brain = factory.Services.GetRequiredService<IDecisionService>();
            createRunner = decisions =>
                (IEpisodeRunner)ActivatorUtilities.CreateInstance(factory.Services, runner.GetType(), decisions);
        }

        /// <param name="setup">The brain is always GoRight.</param>
        public async Task<Played> PlayAsync(EpisodeSetup setup)
        {
            var notes = new Notes(brain);
            var result = await createRunner(notes)
                .RunAsync(setup with { ActorBrain = BrainKind.GoRight }, notes, CancellationToken.None);
            return new Played(notes.InitialState!, notes.VisibleAtStart!, notes.Observations, notes.Actions, result);
        }

        public ValueTask DisposeAsync() => factory.DisposeAsync();
    }

    private sealed class Notes(IDecisionService real) : IDecisionService, IEpisodeDecisions, IEpisodeListener
    {
        private IEpisodeDecisions? session;

        public WorldState? InitialState { get; private set; }

        public Position[]? VisibleAtStart { get; private set; }

        public List<string> Observations { get; } = [];

        public List<ActorAction> Actions { get; } = [];

        public IEpisodeDecisions StartEpisode(DecisionSetup setup)
        {
            session = real.StartEpisode(setup);
            return this;
        }

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
        {
            var observation = observations.Single();
            VisibleAtStart ??= [.. observation.VisibleCells.Select(cell => cell.Position)];
            Observations.Add(Describe(observation));
            var decisions = await session!.DecideAsync(observations, cancellationToken);
            Actions.Add(decisions.Single().Action);
            return decisions;
        }

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            InitialState = initialState;
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;

        private static string Describe(Observation observation) =>
            $"{observation with { VisibleCells = [] }}: " + string.Join(' ', observation.VisibleCells
                .OrderBy(cell => (cell.Position.Y, cell.Position.X))
                .Select(cell => $"{cell.Position.X},{cell.Position.Y}={string.Join('+', cell.Objects)}"));
    }
}
