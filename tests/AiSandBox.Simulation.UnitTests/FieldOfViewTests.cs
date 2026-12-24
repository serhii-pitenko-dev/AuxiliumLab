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
            new Actor(1, vision.Actor),
            .. vision.Targets.Select((cell, number) => new Exit(2 + number, cell)),
            .. vision.Blocks.Select((cell, number) => new Block(100 + number, cell)),
        ];

        var visible = FieldOfView.FindVisibleCells(
            size, FieldOfView.FindOpaqueCells(size, objects), vision.Actor, vision.Radius);

        Assert.AreSequenceEqual(vision.Rows, Draw(vision, [.. visible.Select(size.PositionAt)]));
        Assert.AreSequenceEqual(vision.Visible.Select(size.IndexOf), visible);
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
