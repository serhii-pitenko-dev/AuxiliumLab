using System.Globalization;
using System.Text.RegularExpressions;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>
/// Requirement 8 of spec 0011: where the line, the arrow and the marks of a trail are. The numbers come from the rule: the
/// arrow ends at the circle of the actor, and a mark is inside the actor's own cell with its whole width. In the drawing one
/// unit is a cell, and Y grows down.
/// </summary>
[TestClass]
public sealed class TrailDrawingTests
{
    private const int Width = 5;
    private const int Height = 4;

    /// <summary>The numbers of a drawing are rounded to four decimals.</summary>
    private const double Rounding = 0.0002;

    /// <summary>The size of a small map, where a cell is 64 pixels large.</summary>
    private const double Radius = 0.36;
    private const double Stroke = 0.08;

    [TestMethod]
    [DataRow("up", 0, 1)]
    [DataRow("down", 0, -1)]
    [DataRow("left", -1, 0)]
    [DataRow("right", 1, 0)]
    [DataRow("up-left", -1, 1)]
    [DataRow("up-right", 1, 1)]
    [DataRow("down-left", -1, -1)]
    [DataRow("down-right", 1, -1)]
    public async Task ArrowPointsInTheDirectionOfTheMoveAndTouchesTheActor(string action, int x, int y)
    {
        var from = new PositionDto(2, 1);
        var to = new PositionDto(2 + x, 1 + y);
        var drawing = await DrawAsync(to, new ViewedStepDto(1, 1, 1, from, action, "moved", [new(1, from, to)]));

        // The direction with the length 1, down is positive.
        var length = Math.Sqrt((x * x) + (y * y));
        var (dx, dy) = (x / length, -y / length);
        var (start, actor) = (Center(from), Center(to));
        Assert.HasCount(2, drawing.Line);
        AssertPoint(start, drawing.Line[0]);
        Assert.HasCount(3, drawing.Arrow);
        var tip = drawing.Arrow[0];
        AssertPoint((actor.X - (dx * Radius), actor.Y - (dy * Radius)), tip);
        Assert.AreEqual(drawing.ActorRadius, Distance(tip, actor), Rounding);

        // The line ends in the middle of the back side of the arrow, which lies across the direction.
        var (left, right) = (drawing.Arrow[1], drawing.Arrow[2]);
        var back = ((left.X + right.X) / 2, (left.Y + right.Y) / 2);
        AssertPoint(back, drawing.Line[1]);
        Assert.AreEqual(0, ((right.X - left.X) * dx) + ((right.Y - left.Y) * dy), Rounding);
        var size = Distance(tip, back);
        Assert.IsGreaterThan(Stroke, size);
        AssertPoint((tip.X - (dx * size), tip.Y - (dy * size)), back);
    }

    /// <summary>By a block in the middle of the map; at the edges and in the corners by the end of the grid.</summary>
    [TestMethod]
    [DataRow("up-left", -1, 1)]
    [DataRow("up-right", 1, 1)]
    [DataRow("down-left", -1, -1)]
    [DataRow("down-right", 1, -1)]
    public async Task MarkOfADiagonalMoveIsAcrossTheCornerOfTheOwnCell(string action, int x, int y)
    {
        PositionDto[] cells =
        [
            new(2, 1), new(x < 0 ? 0 : Width - 1, 1), new(2, y < 0 ? 0 : Height - 1),
            new(x < 0 ? 0 : Width - 1, y < 0 ? 0 : Height - 1),
        ];
        foreach (var cell in cells)
        {
            var drawing = await DrawAsync(cell, new ViewedStepDto(1, 1, 1, cell, action, "blocked", []));

            Assert.IsEmpty(drawing.Line);
            var mark = Assert.ContainsSingle(drawing.Marks);
            Assert.HasCount(2, mark);
            var center = Center(cell);
            var ends = mark.Select(point => (X: (point.X - center.X) * x, Y: (point.Y - center.Y) * -y)).ToArray();

            // Seen from the centre towards the target: one end at the side of the cell, the other at its upper or lower side.
            const double far = 0.5 - (Stroke / 2);
            const double near = far - 0.35;
            AssertPoint((far, near), ends[0]);
            AssertPoint((near, far), ends[1]);

            // Whatever the numbers are: inside the cell with the width, across the direction, and not on the actor.
            var width = drawing.MarkWidth / 2 / Math.Sqrt(2);
            Assert.IsTrue(ends.All(end => end.X > 0 && end.Y > 0 && end.X + width <= 0.5 && end.Y + width <= 0.5));
            Assert.AreEqual(ends[0].X - ends[1].X, ends[1].Y - ends[0].Y, Rounding);
            var middle = Distance(((ends[0].X + ends[1].X) / 2, (ends[0].Y + ends[1].Y) / 2), (0, 0));
            Assert.IsGreaterThan(drawing.ActorRadius, middle - (drawing.MarkWidth / 2));
        }
    }

    [TestMethod]
    [DataRow("up", 0, 1)]
    [DataRow("down", 0, -1)]
    [DataRow("left", -1, 0)]
    [DataRow("right", 1, 0)]
    public async Task MarkOfAStraightMoveIsOnTheSideOfTheCell(string action, int x, int y)
    {
        var cell = new PositionDto(2, 1);
        var drawing = await DrawAsync(cell, new ViewedStepDto(1, 1, 1, cell, action, "blocked", []));

        var mark = Assert.ContainsSingle(drawing.Marks).OrderBy(point => point.X + point.Y).ToArray();
        var (middleX, middleY) = (Center(cell).X + (x * (0.5 - (Stroke / 2))), Center(cell).Y - (y * (0.5 - (Stroke / 2))));
        var (alongX, alongY) = (y == 0 ? 0 : 0.35, x == 0 ? 0 : 0.35);
        AssertPoint((middleX - alongX, middleY - alongY), mark[0]);
        AssertPoint((middleX + alongX, middleY + alongY), mark[1]);
    }

    /// <summary>The mark stays in the cell where the actor was blocked; the line goes on through the centres.</summary>
    [TestMethod]
    public async Task BlockedDiagonalStepFollowedByMovesInTheSameTurn()
    {
        PositionDto start = new(0, 1), middle = new(1, 2), end = new(2, 1);
        var drawing = await DrawAsync(
            end,
            new ViewedStepDto(1, 1, 1, start, "down-left", "blocked", []),
            new ViewedStepDto(2, 1, 1, start, "up-right", "moved", [new(1, start, middle)]),
            new ViewedStepDto(3, 1, 1, middle, "down-right", "moved", [new(1, middle, end)]));

        var mark = Assert.ContainsSingle(drawing.Marks);
        AssertPoint((0.5 - 0.46, 2.5 + 0.11), mark[0]);
        AssertPoint((0.5 - 0.11, 2.5 + 0.46), mark[1]);
        Assert.HasCount(3, drawing.Line);
        AssertPoint((0.5, 2.5), drawing.Line[0]);
        AssertPoint((1.5, 1.5), drawing.Line[1]);
        var side = Radius / Math.Sqrt(2);
        AssertPoint((2.5 - side, 2.5 - side), drawing.Arrow[0]);
    }

    private static (double X, double Y) Center(PositionDto cell) => (cell.X + 0.5, Height - cell.Y - 0.5);

    private static double Distance((double X, double Y) one, (double X, double Y) other) =>
        Math.Sqrt(Math.Pow(one.X - other.X, 2) + Math.Pow(one.Y - other.Y, 2));

    private static void AssertPoint((double X, double Y) expected, (double X, double Y) actual) =>
        Assert.IsLessThan(Rounding, Distance(expected, actual), $"Expected {expected}, but was {actual}.");

    /// <summary>What the map shows after the steps of one turn. The actor is in the cell.</summary>
    private static async Task<Drawing> DrawAsync(PositionDto cell, params ViewedStepDto[] turn)
    {
        await using var context = new UiTestContext();
        var map = context.Render<MapView>(parameters => parameters
            .Add(view => view.Map, EpisodeMap.From(new(
                Width,
                Height,
                [new MapObjectDto { Id = 1, Kind = "actor", X = cell.X, Y = cell.Y }],
                Visible: null,
                Explored: null,
                EnemyView: null,
                Actors: [])))
            .Add(view => view.Trail, Trail.From(turn)));
        var marks = map.FindAll(".map-bump");
        return new Drawing(
            [.. map.FindAll(".map-trail").SelectMany(path => GetPoints(path.GetAttribute("d")))],
            [.. map.FindAll(".map-trail-end").SelectMany(path => GetPoints(path.GetAttribute("d")))],
            [.. marks.Select(path => GetPoints(path.GetAttribute("d")))],
            GetNumber(map.Find(".map-actor").GetAttribute("r")),
            marks.Count == 0 ? 0 : GetNumber(marks[0].GetAttribute("stroke-width")));
    }

    private static (double X, double Y)[] GetPoints(string? path) =>
    [
        .. Regex.Matches(path!, "[ML]([^ ]+) ([^LZ]+)")
            .Select(point => (GetNumber(point.Groups[1].Value), GetNumber(point.Groups[2].Value))),
    ];

    private static double GetNumber(string? text) => double.Parse(text!, CultureInfo.InvariantCulture);

    private sealed record Drawing(
        (double X, double Y)[] Line,
        (double X, double Y)[] Arrow,
        (double X, double Y)[][] Marks,
        double ActorRadius,
        double MarkWidth);
}
