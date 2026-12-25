using System.Collections.Concurrent;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>Spec 0012, AC-2 and AC-3: the GoRight brain finds the exit on every map, with the real engine.</summary>
[TestClass]
public sealed class GoRightMapsTests
{
    private const int GeneratedMaps = 1000;

    private static readonly int[] Radii = [0, 1, 2, 5];
    private static readonly long[] SeedsOfBothSides = [BrainCase.SeedOfUp, BrainCase.SeedOfDown];

    public required TestContext TestContext { get; init; }

    /// <param name="maps">
    /// How many have a way to the exit. The five numbers together are the 2,516,752 runs of the spec, with 4 radii and 2 sides.
    /// </param>
    [TestMethod]
    [DataRow(4, 3, 118_288)]
    [DataRow(3, 4, 118_288)]
    [DataRow(5, 2, 18_528)]
    [DataRow(2, 5, 18_528)]
    [DataRow(12, 1, 40_962)]
    public async Task ExitIsReachedOnEveryLayoutOfASmallGrid(int width, int height, int maps)
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var failures = new ConcurrentQueue<string>();
        var played = 0;

        // The bits of a layout are the cells with a block.
        await Parallel.ForAsync(0, 1 << (width * height), TestContext.CancellationToken, async (layout, _) =>
        {
            foreach (var state in GetMaps(width, height, layout))
            {
                await PlayAllAsync(runner, state, failures);
                Interlocked.Increment(ref played);
            }
        });

        AssertNone(failures);
        Assert.AreEqual(maps, played);
    }

    [TestMethod]
    public async Task ExitIsReachedOnEveryGeneratedMap()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var failures = new ConcurrentQueue<string>();

        await Parallel.ForAsync(1, GeneratedMaps + 1, TestContext.CancellationToken, async (seed, _) =>
            await PlayAllAsync(runner, await GenerateAsync(runner, seed), failures));

        AssertNone(failures);
    }

    [TestMethod]
    public async Task WholeMapVisionGivesTheShortestPath()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var failures = new ConcurrentQueue<string>();

        await Parallel.ForAsync(1, GeneratedMaps + 1, TestContext.CancellationToken, async (seed, _) =>
        {
            var state = await GenerateAsync(runner, seed);
            var expected = GridPaths.FindShortestPath(state);
            foreach (var side in SeedsOfBothSides)
            {
                var result = await PlayAsync(runner, state, EpisodeLimits.WholeMapVision, side);
                if ((result.Outcome, result.Steps) != (EpisodeOutcome.ExitReached, expected))
                {
                    failures.Enqueue($"Map {seed}, episode seed {side}: {result}, but the shortest path is {expected}");
                }
            }
        });

        AssertNone(failures);
    }

    /// <summary>Every place of the actor and the exit from which there is a way.</summary>
    private static IEnumerable<WorldState> GetMaps(int width, int height, int layout)
    {
        var cells = Enumerable.Range(0, width * height).ToArray();
        var free = cells.Where(cell => !IsBlock(cell)).ToArray();
        GridObjectState[] blocks =
        [
            .. cells.Where(IsBlock).Select((cell, index) => new GridObjectState(GridObjectKind.Block, 3 + index, At(cell))),
        ];
        foreach (var exit in free)
        {
            var moves = GridPaths.FindMovesTo(At(exit), width, height, IsBlock);
            foreach (var actor in free.Where(cell => moves[cell] > 0))
            {
                yield return new WorldState(width, height,
                [
                    new(GridObjectKind.Actor, 1, At(actor)), new(GridObjectKind.Exit, 2, At(exit)), .. blocks,
                ]);
            }
        }

        bool IsBlock(int cell) => (layout >> cell & 1) == 1;

        Position At(int cell) => new(cell % width, cell / width);
    }

    private static async Task<WorldState> GenerateAsync(IEpisodeRunner runner, int seed)
    {
        var listener = new StartListener();
        var map = new MapSettings { Width = 2 + (seed % 29), Height = 1 + (7 * seed % 30), BlockSharePercent = seed % 51 };
        await runner.RunAsync(new EpisodeSetup { Seed = seed, Map = map, MaxTurns = 1 }, listener, CancellationToken.None);
        return listener.InitialState!;
    }

    /// <summary>With every radius and both sides.</summary>
    private static async Task PlayAllAsync(IEpisodeRunner runner, WorldState state, ConcurrentQueue<string> failures)
    {
        foreach (var radius in Radii)
        {
            foreach (var seed in SeedsOfBothSides)
            {
                var result = await PlayAsync(runner, state, radius, seed);
                if (result.Outcome != EpisodeOutcome.ExitReached)
                {
                    failures.Enqueue(
                        $"{state.Width}x{state.Height}, radius {radius}, {result}: {string.Join(", ", state.Objects)}");
                }
            }
        }
    }

    private static Task<EpisodeResult> PlayAsync(IEpisodeRunner runner, WorldState state, int radius, long seed) =>
        runner.RunAsync(
            new EpisodeSetup
            {
                Seed = seed,
                InitialState = state,
                MaxTurns = 4 * state.Width * state.Height,
                ActorSpeed = 1,
                VisionRadius = radius,
                ActorBrain = BrainKind.GoRight,
            },
            new StartListener(),
            CancellationToken.None);

    private static void AssertNone(ConcurrentQueue<string> failures) =>
        Assert.IsEmpty(failures, string.Join('\n', failures.Take(5)));

    private sealed class StartListener : IEpisodeListener
    {
        public WorldState? InitialState { get; private set; }

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            InitialState = initialState;
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
