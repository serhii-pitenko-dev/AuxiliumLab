using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class MapGenerationTests
{
    private static readonly long[] SpecialSeeds = [0, -1, long.MinValue, long.MaxValue];

    /// <summary>The settings and seeds of the file with the stored maps, in its order.</summary>
    private static readonly (int Width, int Height, int Share, long Seed)[] StoredMaps =
    [
        .. from size in new (int Width, int Height)[] { (2, 10), (10, 2), (3, 3), (4, 4), (10, 10), (30, 30) }
           from share in new[] { 20, 50 }
           from seed in new[] { 1, 2, 3, -1, long.MaxValue }
           select (size.Width, size.Height, share, seed),
    ];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(2, 1, 100)]
    [DataRow(2, 2, 100)]
    [DataRow(3, 3, 100)]
    [DataRow(2, 10, 100)]
    [DataRow(10, 2, 100)]
    [DataRow(10, 10, 100)]
    [DataRow(100, 100, 5)]
    public async Task ActorIsInFirstColumnAndExitInLastWithPathBetween(int width, int height, int seedCount)
    {
        foreach (var share in new[] { 0, 20, 50 })
        {
            foreach (var seed in Seeds(seedCount))
            {
                var state = await GenerateAsync(width, height, share, seed);

                var map = $"{width}x{height}, {share}%, seed {seed}";
                Assert.AreEqual((width, height), (state.Width, state.Height), map);
                Assert.AreEqual(0, Find(state, GridObjectKind.Actor).Position.X, map);
                Assert.AreEqual(width - 1, Find(state, GridObjectKind.Exit).Position.X, map);
                Assert.AreEqual(1, Find(state, GridObjectKind.Actor).Id, map);
                Assert.AreEqual(2, Find(state, GridObjectKind.Exit).Id, map);
                CollectionAssert.AreEquivalent(
                    Enumerable.Range(3, state.Objects.Count - 2).ToArray(),
                    Blocks(state).Select(block => block.Id).ToArray(),
                    map);
                Assert.IsTrue(state.Objects.All(item => IsInside(state, item.Position)), map);
                Assert.HasCount(state.Objects.Count, state.Objects.Select(item => item.Position).ToHashSet(), map);
                Assert.IsTrue(HasPath(state, BlockedCells(state)), map);
            }
        }
    }

    [TestMethod]
    public async Task DefaultMapHasExactly19Blocks()
    {
        foreach (var seed in Seeds(500))
        {
            Assert.HasCount(19, Blocks(await GenerateAsync(10, 10, 20, seed)), $"Seed {seed}");
        }
    }

    [TestMethod]
    public async Task PathThatNeedsAllCellsGetsNoBlocks()
    {
        foreach (var seed in Seeds(20))
        {
            Assert.IsEmpty(Blocks(await GenerateAsync(4, 1, 50, seed)), $"Seed {seed}");
        }
    }

    [TestMethod]
    [DataRow(3, 3)]
    [DataRow(2, 10)]
    [DataRow(10, 2)]
    [DataRow(4, 4)]
    public async Task FewerBlocksThanTheTargetOnlyWhenNoOtherBlockKeepsThePath(int width, int height)
    {
        var target = ((width * height) - 2) * 50 / 100;
        var smallerMaps = 0;
        foreach (var seed in Seeds(500))
        {
            var state = await GenerateAsync(width, height, 50, seed);
            var blocked = BlockedCells(state);
            Assert.IsLessThanOrEqualTo(target, blocked.Count, $"Seed {seed}");
            if (blocked.Count == target)
            {
                continue;
            }

            smallerMaps++;
            var taken = state.Objects.Select(item => item.Position).ToHashSet();
            foreach (var free in Cells(state).Where(cell => !taken.Contains(cell)))
            {
                Assert.IsFalse(HasPath(state, [.. blocked, free]), $"Seed {seed}: a block fits in {free}.");
            }
        }

        Assert.IsGreaterThan(0, smallerMaps, "No map had fewer blocks: the test has checked nothing.");
    }

    [TestMethod]
    public async Task RowsAndBlocksAreSpreadOverTheWholeGrid()
    {
        var maps = new List<WorldState>();
        for (var seed = 1; seed <= 100; seed++)
        {
            maps.Add(await GenerateAsync(10, 10, 20, seed));
        }

        var rows = Enumerable.Range(0, 10).ToArray();
        CollectionAssert.AreEquivalent(rows, Rows(GridObjectKind.Actor));
        CollectionAssert.AreEquivalent(rows, Rows(GridObjectKind.Exit));
        Assert.HasCount(100, maps.SelectMany(BlockedCells).ToHashSet());
        Assert.HasCount(100, maps.Select(TextWorld.Describe).ToHashSet());

        int[] Rows(GridObjectKind kind) => [.. maps.Select(map => Find(map, kind).Position.Y).Distinct()];
    }

    /// <summary>
    /// The maps in the file were generated before the engine knew diagonal moves (feature 0011). The file is never written
    /// again from newer code: a map that differs means that an old seed has another map now.
    /// </summary>
    [TestMethod]
    public async Task StoredMapsAreGeneratedAgain()
    {
        var stored = await File.ReadAllLinesAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "generated-maps.txt"), TestContext.CancellationToken);

        Assert.HasCount(StoredMaps.Length, stored);
        foreach (var ((width, height, share, seed), expected) in StoredMaps.Zip(stored))
        {
            var state = await GenerateAsync(width, height, share, seed);

            Assert.AreEqual(expected, $"{share}%, seed {seed}, {TextWorld.Describe(state)}");
        }
    }

    /// <summary>
    /// Two of the stored maps would be others if a diagonal way were enough. They have fewer blocks than the target, so
    /// every cell was tried, and one was skipped although a diagonal way would have been left.
    /// </summary>
    [TestMethod]
    [DataRow(10, 2, 1)]
    [DataRow(2, 10, 3)]
    public async Task BlockThatLeavesOnlyADiagonalWayIsSkipped(int width, int height, long seed)
    {
        const int share = 50;
        Assert.Contains((width, height, share, seed), StoredMaps);

        var state = await GenerateAsync(width, height, share, seed);

        var blocked = BlockedCells(state);
        Assert.IsLessThan(((width * height) - 2) * share / 100, blocked.Count);
        var taken = state.Objects.Select(item => item.Position).ToHashSet();
        var skipped = Cells(state).Where(cell => !taken.Contains(cell)).ToArray();
        Assert.IsTrue(skipped.All(cell => !HasPath(state, [.. blocked, cell])));
        Assert.IsTrue(skipped.Any(cell => HasPath(state, [.. blocked, cell], diagonals: true)));
    }

    private static IEnumerable<long> Seeds(int count) => SpecialSeeds
        .Concat(Enumerable.Range(1, count).Select(number => number % 2 == 0 ? number : -number * 1_000_003L))
        .Take(count);

    private Task<WorldState> GenerateAsync(int width, int height, int share, long seed) => Episodes.GenerateAsync(
        new MapSettings { Width = width, Height = height, BlockSharePercent = share }, seed, TestContext.CancellationToken);

    private static GridObjectState Find(WorldState state, GridObjectKind kind) =>
        state.Objects.Single(item => item.Kind == kind);

    private static GridObjectState[] Blocks(WorldState state) =>
        [.. state.Objects.Where(item => item.Kind == GridObjectKind.Block)];

    private static HashSet<Position> BlockedCells(WorldState state) => [.. Blocks(state).Select(block => block.Position)];

    private static IEnumerable<Position> Cells(WorldState state) =>
        from x in Enumerable.Range(0, state.Width) from y in Enumerable.Range(0, state.Height) select new Position(x, y);

    private static bool IsInside(WorldState state, Position cell) =>
        cell.X >= 0 && cell.X < state.Width && cell.Y >= 0 && cell.Y < state.Height;

    /// <summary>Written for the tests, independent of the engine: fills the free cells from the actor on.</summary>
    private static bool HasPath(WorldState state, HashSet<Position> blocked, bool diagonals = false)
    {
        var goal = Find(state, GridObjectKind.Exit).Position;
        var open = new Stack<Position>([Find(state, GridObjectKind.Actor).Position]);
        var seen = new HashSet<Position>(open);
        while (open.TryPop(out var cell))
        {
            if (cell == goal)
            {
                return true;
            }

            var (x, y) = cell;
            Position[] straight = [new(x, y + 1), new(x, y - 1), new(x - 1, y), new(x + 1, y)];
            Position[] diagonal = [new(x - 1, y + 1), new(x + 1, y + 1), new(x - 1, y - 1), new(x + 1, y - 1)];
            foreach (var next in diagonals ? [.. straight, .. diagonal] : straight)
            {
                if (IsInside(state, next) && !blocked.Contains(next) && seen.Add(next))
                {
                    open.Push(next);
                }
            }
        }

        return false;
    }
}
