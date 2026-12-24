using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The shortest path in the result of an episode. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class ShortestPathTests
{
    private const int Unknown = int.MaxValue;

    private static readonly (ActorAction Action, int X, int Y)[] Moves =
    [
        (ActorAction.Up, 0, 1), (ActorAction.Down, 0, -1), (ActorAction.Left, -1, 0), (ActorAction.Right, 1, 0),
        (ActorAction.UpLeft, -1, 1), (ActorAction.UpRight, 1, 1),
        (ActorAction.DownLeft, -1, -1), (ActorAction.DownRight, 1, -1),
    ];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("AE", 1, DisplayName = "Exit next to the actor")]
    [DataRow("...E/..../A...", 3, DisplayName = "Free grid")]
    [DataRow("A#E/.#./...", 4, DisplayName = "Detour around blocks")]
    [DataRow("E#.../.#.#./...#A", 6, DisplayName = "Only way, with turns back")]
    [DataRow("#E/A#", 1, DisplayName = "Only a diagonal way between two blocks")]
    [DataRow("..#.E/A.#../.#.../#....", 4, DisplayName = "Only a diagonal way, through a wall of corners")]
    [DataRow("A#../.#.E/....", 4, DisplayName = "The diagonal way is shorter than the straight one of 6")]
    public async Task ResultHasTheKnownShortestPath(string world, int expected)
    {
        var setup = new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse(world), MaxTurns = 1 };

        var result = await Episodes.RunAsync(
            new ScriptedDecisionService(ActorAction.Stay), setup, new RecordingListener(), TestContext.CancellationToken);

        Assert.AreEqual(expected, result.ShortestPath);
    }

    /// <summary>The brain walks along the distances of the test, so its steps are the proof that they are right.</summary>
    [TestMethod]
    [DataRow(2, 1, 20)]
    [DataRow(2, 10, 100)]
    [DataRow(10, 2, 100)]
    [DataRow(10, 10, 300)]
    [DataRow(30, 30, 20)]
    [DataRow(100, 100, 2)]
    public async Task GeneratedMapHasTheShortestPathOfAnIndependentSearch(int width, int height, int seeds)
    {
        var detours = 0;
        foreach (var share in new[] { 0, 20, 50 })
        {
            for (var seed = 1; seed <= seeds; seed++)
            {
                int[,]? distances = null;
                var expected = Unknown;
                var brain = new DelegateDecisionService(observation =>
                {
                    distances ??= GetDistancesToTheExit(observation);
                    var (x, y) = observation.Position;
                    if (expected == Unknown)
                    {
                        expected = distances[x, y];
                    }

                    var step = Moves.First(move => IsInside(distances, x + move.X, y + move.Y)
                        && distances[x + move.X, y + move.Y] == distances[x, y] - 1);
                    return ValueTask.FromResult<IReadOnlyList<ActorDecision>>([new(observation.ActorId, step.Action)]);
                });
                var listener = new RecordingListener();

                var result = await Episodes.RunAsync(
                    brain,
                    new EpisodeSetup
                    {
                        Seed = seed,
                        Map = new MapSettings { Width = width, Height = height, BlockSharePercent = share },
                        MaxTurns = 10_000,
                        VisionRadius = EpisodeLimits.WholeMapVision,
                    },
                    listener,
                    TestContext.CancellationToken);

                var map = $"{width}x{height}, {share}%, seed {seed}";
                Assert.AreEqual(expected, result.ShortestPath, map);
                Assert.AreEqual((EpisodeOutcome.ExitReached, expected, 0), (result.Outcome, result.Steps, result.BlockedSteps), map);
                var ends = listener.InitialStates.Single().Objects.Where(item => item.Kind != GridObjectKind.Block)
                    .Select(item => item.Position).ToArray();
                detours += expected > Math.Max(Math.Abs(ends[0].X - ends[1].X), Math.Abs(ends[0].Y - ends[1].Y)) ? 1 : 0;
            }
        }

        Assert.IsTrue(detours > 0 || Math.Min(width, height) < 10, "No map had a detour: the test has checked too little.");
    }

    /// <summary>
    /// Not a search from cell to cell like that of the engine: all cells are corrected by their neighbors again and again
    /// until none changes any more.
    /// </summary>
    private static int[,] GetDistancesToTheExit(Observation observation)
    {
        var distances = new int[observation.GridWidth, observation.GridHeight];
        var closed = new bool[observation.GridWidth, observation.GridHeight];
        foreach (var cell in observation.VisibleCells)
        {
            var (x, y) = cell.Position;
            distances[x, y] = cell.Objects.Any(item => item.Kind == GridObjectKind.Exit) ? 0 : Unknown;
            closed[x, y] = cell.Objects.Any(item => item.Kind == GridObjectKind.Block);
        }

        bool changed;
        do
        {
            changed = false;
            for (var x = 0; x < observation.GridWidth; x++)
            {
                for (var y = 0; y < observation.GridHeight; y++)
                {
                    foreach (var move in Moves)
                    {
                        if (!closed[x, y]
                            && IsInside(distances, x + move.X, y + move.Y)
                            && distances[x + move.X, y + move.Y] is var next and not Unknown
                            && next + 1 < distances[x, y])
                        {
                            distances[x, y] = next + 1;
                            changed = true;
                        }
                    }
                }
            }
        }
        while (changed);
        return distances;
    }

    private static bool IsInside(int[,] grid, int x, int y) =>
        x >= 0 && x < grid.GetLength(0) && y >= 0 && y < grid.GetLength(1);
}
