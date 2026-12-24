using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>Whole episodes with Host's own registration and the real Random brain.</summary>
[TestClass]
public sealed class EpisodeTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task SameSetupGivesTheSameEpisodeAlsoNextToOthers()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        EpisodeSetup[] setups =
        [
            .. Enumerable.Range(1, 40).Select(seed => new EpisodeSetup { Seed = seed * 7919L, Map = new MapSettings() }),
        ];
        var expected = new List<string>();
        foreach (var setup in setups)
        {
            expected.Add((await RunAsync(runner, setup)).Text);
        }

        // Every episode twice, all at the same time.
        var runs = setups.Concat(setups)
            .Select(setup => Task.Run(() => RunAsync(runner, setup), TestContext.CancellationToken))
            .ToArray();
        var parallel = (await Task.WhenAll(runs)).Select(episode => episode.Text).ToArray();

        CollectionAssert.AreEqual(expected.Concat(expected).ToArray(), parallel);
    }

    /// <summary>The Random brain does not read what the actor sees, so the vision changes nothing (spec 0009).</summary>
    [TestMethod]
    public async Task EpisodeIsTheSameWithEveryVisionRadius()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        for (var seed = 1; seed <= 20; seed++)
        {
            var setup = new EpisodeSetup { Seed = seed * 7919L, Map = new MapSettings() };
            var episodes = new HashSet<string>();
            foreach (var radius in new[] { -1, 0, 1, 5, 100 })
            {
                episodes.Add((await RunAsync(runner, setup with { VisionRadius = radius })).Text);
            }

            Assert.HasCount(1, episodes, $"Seed {setup.Seed}");
        }
    }

    [TestMethod]
    public async Task DifferentSeedsGiveDifferentActions()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var sequences = new HashSet<string>();
        for (var seed = 1; seed <= 20; seed++)
        {
            var episode = await RunAsync(runner, new EpisodeSetup { Seed = seed, Map = new MapSettings() });
            // The same number of actions of each, so that a different length alone does not count.
            sequences.Add(string.Join(' ', episode.Steps.Take(10).Select(step => step.Action)));
        }

        Assert.IsGreaterThan(1, sequences.Count);
    }

    [TestMethod]
    public async Task SmallestGridsAlwaysEndWithAnOutcome()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        foreach (var (width, height) in new[] { (2, 1), (2, 2), (3, 3) })
        {
            foreach (var share in new[] { 0, 20, 50 })
            {
                for (var seed = -25; seed < 25; seed++)
                {
                    var map = new MapSettings { Width = width, Height = height, BlockSharePercent = share };

                    var episode = await RunAsync(runner, new EpisodeSetup { Seed = seed, Map = map, MaxTurns = 5 });

                    var name = $"{width}x{height}, {share}%, seed {seed}";
                    var result = episode.Result;
                    var exit = episode.InitialState.Objects.Single(item => item.Kind == GridObjectKind.Exit);
                    var last = episode.Steps.SelectMany(step => step.Changes).LastOrDefault().Position;
                    var moved = episode.Steps.Any(step => step.Changes.Count > 0);
                    Assert.AreEqual(
                        moved && last == exit.Position ? EpisodeOutcome.ExitReached : EpisodeOutcome.TurnLimitReached,
                        result.Outcome,
                        name);
                    Assert.IsTrue(result.Outcome == EpisodeOutcome.ExitReached || result.Turns == 5, name);
                    Assert.HasCount(result.Steps, episode.Steps, name);
                }
            }
        }
    }

    /// <summary>
    /// Fails when a change gives old seeds another episode. When that is intended, store the new text; whether the rules
    /// are right is checked by the other tests.
    /// </summary>
    [TestMethod]
    public async Task EpisodeOfAnOldSeedHasNotChanged()
    {
        // The map, for the eye:
        // # # # . E
        // A # . . .
        // . . . . .
        // . # # # .
        const string reference = """
            5x4
            Actor 1 at 0,2
            Exit 2 at 4,3
            Block 3 at 3,0
            Block 4 at 1,2
            Block 5 at 2,0
            Block 6 at 2,3
            Block 7 at 0,3
            Block 8 at 1,3
            Block 9 at 1,0
            1: turn 1, actor 1, Left, Blocked
            2: turn 1, actor 1, UpLeft, Blocked
            3: turn 1, actor 1, UpRight, Blocked
            4: turn 2, actor 1, Down, Moved 1 to 0,1
            5: turn 2, actor 1, UpLeft, Blocked
            6: turn 2, actor 1, Stay, Stayed
            7: turn 3, actor 1, Down, Moved 1 to 0,0
            8: turn 3, actor 1, UpRight, Moved 1 to 1,1
            9: turn 3, actor 1, DownLeft, Moved 1 to 0,0
            10: turn 4, actor 1, DownLeft, Blocked
            11: turn 4, actor 1, DownLeft, Blocked
            12: turn 4, actor 1, UpRight, Moved 1 to 1,1
            13: turn 5, actor 1, DownLeft, Moved 1 to 0,0
            14: turn 5, actor 1, Stay, Stayed
            15: turn 6, actor 1, Left, Blocked
            16: turn 6, actor 1, UpRight, Moved 1 to 1,1
            17: turn 6, actor 1, Stay, Stayed
            18: turn 7, actor 1, Left, Moved 1 to 0,1
            19: turn 7, actor 1, Down, Moved 1 to 0,0
            20: turn 7, actor 1, Up, Moved 1 to 0,1
            21: turn 8, actor 1, Up, Moved 1 to 0,2
            22: turn 8, actor 1, Left, Blocked
            23: turn 8, actor 1, DownLeft, Blocked
            24: turn 9, actor 1, Stay, Stayed
            25: turn 10, actor 1, Right, Blocked
            26: turn 10, actor 1, Left, Blocked
            27: turn 10, actor 1, Down, Moved 1 to 0,1
            28: turn 11, actor 1, Down, Moved 1 to 0,0
            29: turn 11, actor 1, Right, Blocked
            30: turn 11, actor 1, DownRight, Blocked
            31: turn 12, actor 1, UpRight, Moved 1 to 1,1
            32: turn 12, actor 1, DownRight, Blocked
            33: turn 12, actor 1, Right, Moved 1 to 2,1
            34: turn 13, actor 1, DownRight, Blocked
            35: turn 13, actor 1, DownRight, Blocked
            36: turn 13, actor 1, Right, Moved 1 to 3,1
            37: turn 14, actor 1, DownLeft, Blocked
            38: turn 14, actor 1, Up, Moved 1 to 3,2
            39: turn 14, actor 1, DownLeft, Moved 1 to 2,1
            40: turn 15, actor 1, Down, Blocked
            41: turn 15, actor 1, Up, Moved 1 to 2,2
            42: turn 15, actor 1, Right, Moved 1 to 3,2
            43: turn 16, actor 1, UpLeft, Blocked
            44: turn 16, actor 1, UpRight, Moved 1 to 4,3
            ExitReached, turns 16, steps 44, blocked 19, seed -398, shortest path 4
            """;
        await using var factory = new HostFactory();
        var setup = new EpisodeSetup
        {
            Seed = -398,
            Map = new MapSettings { Width = 5, Height = 4, BlockSharePercent = 40 },
            MaxTurns = 20,
            ActorSpeed = 3,
        };

        var episode = await RunAsync(factory.Services.GetRequiredService<IEpisodeRunner>(), setup);

        Assert.AreEqual(reference.ReplaceLineEndings("\n"), episode.Text);
    }

    private static async Task<Episode> RunAsync(IEpisodeRunner runner, EpisodeSetup setup)
    {
        var listener = new Listener();
        var result = await runner.RunAsync(setup, listener, CancellationToken.None);
        return new Episode(listener.InitialStates.Single(), listener.Steps, result);
    }

    private sealed record Episode(WorldState InitialState, List<EpisodeStep> Steps, EpisodeResult Result)
    {
        /// <summary>The whole content, one line for each object, each step and the result.</summary>
        public string Text => string.Join('\n',
        [
            $"{InitialState.Width}x{InitialState.Height}",
            .. InitialState.Objects.OrderBy(item => item.Id).Select(item =>
                $"{item.Kind} {item.Id} at {item.Position.X},{item.Position.Y}"),
            .. Steps.Select(step => string.Join(' ',
            [
                $"{step.Number}: turn {step.Turn}, actor {step.ActorId.Value}, {step.Action}, {step.Result}",
                .. step.Changes.Select(change => $"{change.ObjectId} to {change.Position.X},{change.Position.Y}"),
            ])),
            $"{Result.Outcome}, turns {Result.Turns}, steps {Result.Steps}, blocked {Result.BlockedSteps}, seed {Result.Seed}, "
                + $"shortest path {Result.ShortestPath}",
        ]);
    }

    private sealed class Listener : IEpisodeListener
    {
        public List<WorldState> InitialStates { get; } = [];

        public List<EpisodeStep> Steps { get; } = [];

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            InitialStates.Add(initialState);
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Steps.Add(episodeStep);
            return ValueTask.CompletedTask;
        }
    }
}
