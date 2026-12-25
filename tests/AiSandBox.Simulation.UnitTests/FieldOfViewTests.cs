using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The calculation of the visible cells alone.
/// The expected cells are those of the spec: <see cref="VisionCases"/>.
/// </summary>
[TestClass]
public sealed class FieldOfViewTests
{
    public static IEnumerable<TestDataRow<int>> Cases =>
        VisionCases.All.Select((item, index) => new TestDataRow<int>(index) { DisplayName = item.Name });

    [TestMethod]
    public void EveryCaseOfTheSpecIsThere() =>
        Assert.AreEqual((58, 464), (VisionCases.Drawn.Count, VisionCases.All.Count));

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void VisibleCellsAreThoseOfThePicture(int index)
    {
        var vision = VisionCases.All[index];
        var size = new GridSize(vision.Width, vision.Height);
        GridObject[] objects =
        [
            new Actor(1, ActorSide.Hero, vision.Actor),
            .. vision.Targets.Select((cell, number) => new Exit(2 + number, cell)),
            .. vision.Blocks.Select((cell, number) => new Block(100 + number, cell)),
        ];

        var visible = FieldOfView.FindVisibleCells(
            size, FieldOfView.FindOpaqueCells(size, objects), vision.Actor, vision.Radius);

        Assert.AreSequenceEqual(vision.Rows, Draw(vision, [.. visible.Select(size.PositionAt)]));
        Assert.AreSequenceEqual(vision.Visible.Select(size.IndexOf), visible);
    }

    /// <summary>The second method itself is right for the pictures, which were made before both programs.</summary>
    [TestMethod]
    public void LinesOfSightGiveThePictures()
    {
        foreach (var vision in VisionCases.All)
        {
            var seen = new LinesOfSight(vision.Width, vision.Height, vision.Blocks.ToHashSet()).FindVisible(vision.Actor);

            seen.RemoveWhere(cell => !IsWithinCircle(vision.Actor, cell, vision.Radius));

            Assert.AreSequenceEqual(vision.Rows, Draw(vision, seen), vision.Name);
        }
    }

    [TestMethod]
    [DataRow(4, 3)]
    [DataRow(12, 1)]
    public void EveryLayoutOfASmallGridIsSeenAsByLinesOfSight(int width, int height)
    {
        for (var layout = 0; layout < 1 << (width * height); layout++)
        {
            var blocks = Enumerable.Range(0, width * height).Where(cell => (layout & (1 << cell)) != 0)
                .Select(cell => new Position(cell % width, cell / width));

            AssertSeenAsByLinesOfSight(width, height, [.. blocks], $"Layout {layout}");
        }
    }

    [TestMethod]
    public void RandomMapsAreSeenAsByLinesOfSight()
    {
        const int size = 12;
        var random = new Random(9);
        for (var map = 0; map < 200; map++)
        {
            // 0 to 50%, each share about four times.
            var share = map % 51;
            var cells = Enumerable.Range(0, size * size).ToArray();
            random.Shuffle(cells);
            var blocks = cells.Take(size * size * share / 100).Select(cell => new Position(cell % size, cell / size));

            AssertSeenAsByLinesOfSight(size, size, [.. blocks], $"Map {map}, {share}%");
        }
    }

    [TestMethod]
    public void RunsAreAsLongAsPossibleAndEndWithTheirRow()
    {
        var size = new GridSize(4, 3);

        Assert.AreSequenceEqual(
            [new CellRun(0, 1, 1), new CellRun(0, 3, 3), new CellRun(1, 0, 3), new CellRun(2, 0, 1)],
            FieldOfView.ToRuns(size, [1, 3, 4, 5, 6, 7, 8, 9]));
        Assert.IsEmpty(FieldOfView.ToRuns(size, []));
    }

    [TestMethod]
    public void WholeMapIsNotARadius() => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
        () => FieldOfView.FindVisibleCells(new GridSize(2, 1), new bool[2], new Position(0, 0), EpisodeLimits.WholeMapVision));

    /// <summary>From every free cell and with every radius. Also the rules that need no second method.</summary>
    private static void AssertSeenAsByLinesOfSight(int width, int height, HashSet<Position> blocks, string name)
    {
        var size = new GridSize(width, height);
        var opaque = FieldOfView.FindOpaqueCells(size, blocks.Select((cell, index) => new Block(index + 1, cell)));
        var lines = new LinesOfSight(width, height, blocks);
        Position[] all = [.. Enumerable.Range(0, width * height).Select(cell => new Position(cell % width, cell / width))];
        Position[] free = [.. all.Where(cell => !blocks.Contains(cell))];
        var seenByLines = free.ToDictionary(actor => actor, lines.FindVisible);
        foreach (var radius in new[] { 0, 1, 2, 5, 20 })
        {
            var seen = free.ToDictionary(
                actor => actor,
                actor => FieldOfView.FindVisibleCells(size, opaque, actor, radius)
                    .Select(cell => new Position(cell % width, cell / width)).ToHashSet());
            foreach (var actor in free)
            {
                var circle = all.Where(cell => IsWithinCircle(actor, cell, radius)).ToHashSet();
                if (!seen[actor].SetEquals(seenByLines[actor].Where(circle.Contains))
                    || !seen[actor].IsSubsetOf(circle)
                    || (blocks.Count == 0 && !seen[actor].SetEquals(circle))
                    || seen[actor].Any(cell => !blocks.Contains(cell) && !seen[cell].Contains(actor)))
                {
                    Assert.Fail(
                        $"{name}, radius {radius}, actor {actor}, blocks {string.Join(' ', blocks)}: "
                        + $"seen {string.Join(' ', seen[actor])}, "
                        + $"by lines {string.Join(' ', seenByLines[actor].Where(circle.Contains))}");
                }
            }
        }
    }

    private static bool IsWithinCircle(Position actor, Position cell, int radius)
    {
        var (dx, dy) = (cell.X - actor.X, cell.Y - actor.Y);
        return (dx * dx) + (dy * dy) <= radius * radius;
    }

    /// <summary>The picture with these cells as the visible ones: a failure shows both.</summary>
    private static string[] Draw(VisionCase vision, HashSet<Position> visible) =>
    [
        .. vision.Rows.Select((row, top) => string.Concat(row.Select((sign, x) =>
            (sign, visible.Contains(new Position(x, vision.Height - 1 - top))) switch
            {
                ('A', _) => 'A',
                ('#' or 'x', true) => '#',
                ('#' or 'x', false) => 'x',
                ('E' or 'e', true) => 'E',
                ('E' or 'e', false) => 'e',
                (_, true) => '.',
                (_, false) => '?',
            }))),
    ];
}
