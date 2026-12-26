using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>
/// The field of the drawing begins at x = 76 and is 96 narrower than the drawing; it goes from y = 292 up to y = 20.
/// </summary>
[TestClass]
public sealed class LinePlotterTests
{
    /// <summary>With it the field has 1,010 pixels, 10 for each of 101 units.</summary>
    private const double Width = 1106;

    private static readonly string[] BothSides = [ActorSides.Hero, ActorSides.Enemy];

    /// <summary>The places are 1, 2 and 101 on every axis, in seconds, episodes and steps.</summary>
    private static readonly TrainingPointDto[] Uneven =
    [
        ChartData.Point(1, 5, 1, ChartData.Side(ActorSides.Hero, -4, 10, 1, -1.5)) with
        {
            RunningMilliseconds = 1_000, TotalEpisodes = 1, TotalSteps = 1, Steps = 200,
        },
        ChartData.Point(2, 10, 1, ChartData.Side(ActorSides.Hero, 0, 0, null, null)) with
        {
            RunningMilliseconds = 2_000, TotalEpisodes = 2, TotalSteps = 2, Steps = 100,
        },
        ChartData.Point(3, 0, 2, ChartData.Side(ActorSides.Hero, 6, 10, 0, 1)) with
        {
            RunningMilliseconds = 101_000, TotalEpisodes = 101, TotalSteps = 101, Steps = 300,
        },
    ];

    [TestMethod]
    [DataRow("Success", "M86 156L96 20L1086 292")]
    [DataRow("Found exits", "M86 156L96 20L1086 292")]
    [DataRow("Caught", "M86 156L96 292L1086 20")]
    [DataRow("Turn limit", "M86 292L96 292L1086 292")]
    // 20, 10 and 30 on an axis from 10 to 30.
    [DataRow("Average steps", "M86 156L96 292L1086 20")]
    // -0.4 and 0.6 on an axis from -0.4 to 0.6. The point without a reward is left out.
    [DataRow("Average reward", "M86 292L1086 20")]
    [DataRow("Randomness", "M86 20L1086 292")]
    // -150% is on the edge.
    [DataRow("Prediction", "M86 292L1086 20")]
    public void PointsAreWhereTheirValuesAre(string value, string path)
    {
        foreach (var axis in TrainingAxis.All)
        {
            var drawing = Plot(new LinePlotter(), [Line(Uneven)], value, axis).Lines.Single().Drawing;

            Assert.AreEqual(path, drawing.Path, axis.Name);
            // The first drawn points of the two stages.
            Assert.AreSequenceEqual([0, drawing.X.Count - 1], drawing.Marks);
        }
    }

    [TestMethod]
    public void FirstDrawnPointOfAStageHasTheMarkAlsoWhenAnEarlierOneHasNoValue()
    {
        TrainingPointDto[] points =
        [
            ChartData.Point(1, 1), ChartData.Point(2, 0, 2) with { Episodes = 0 }, ChartData.Point(3, 1, 2), ChartData.Point(4, 1, 2),
        ];

        var drawing = Plot(new LinePlotter(), [Line(points)], "Success").Lines.Single().Drawing;

        Assert.HasCount(3, drawing.X);
        Assert.AreSequenceEqual([0, 1], drawing.Marks);
    }

    [TestMethod]
    public void WhatHasNotChangedIsTheSameObject()
    {
        var plotter = new LinePlotter();
        var (one, two) = (Line(Uneven, 1), Line([.. Uneven], 2));
        var first = Plot(plotter, [one, two], "Success");

        // A poll without new points: only the stages are other objects.
        Assert.AreSame(first, Plot(plotter, [one with { Stages = [] }, two], "Success"));

        // The new point is not further than the axis.
        var longer = one with { Points = [.. Uneven, Uneven[2] with { Number = 4 }] };
        var second = Plot(plotter, [longer, two], "Success");
        Assert.AreNotSame(first.Lines[0].Drawing, second.Lines[0].Drawing);
        Assert.AreSame(first.Lines[1].Drawing, second.Lines[1].Drawing);
        Assert.AreSame(first.HorizontalLabels, second.HorizontalLabels);

        // Another name draws nothing, but the legend has it.
        var renamed = Plot(plotter, [longer with { ShortName = "new" }, two], "Success");
        Assert.AreEqual("new", renamed.Lines[0].Line.ShortName);
        Assert.AreSame(second.Lines[0].Drawing, renamed.Lines[0].Drawing);

        // Another axis moves all lines, but calculates nothing new.
        var narrower = plotter.Plot([longer, two], TrainingAxis.Time, TrainingValue.Success, 500);
        Assert.AreNotSame(second.Lines[1].Drawing, narrower.Lines[1].Drawing);
        Assert.AreSame(second.Lines[1].Drawing.Values, narrower.Lines[1].Drawing.Values);
    }

    [TestMethod]
    public void NearestPointIsNamedWithAllThatLieOnIt()
    {
        var plot = Plot(
            new LinePlotter(),
            [Line(Uneven, 1), Line([Uneven[1]], 2), Line([Uneven[1] with { Exits = 9 }], 3)],
            "Success");

        Assert.AreSequenceEqual([new LineHit(0, 1), new LineHit(1, 0)], LineHits.Find(plot, 97, 25));
        // 90% is at y = 47.2.
        Assert.AreSequenceEqual([new LineHit(2, 0)], LineHits.Find(plot, 97, 45));
        Assert.AreSequenceEqual([new LineHit(0, 2)], LineHits.Find(plot, 700, 200));
        Assert.IsEmpty(LineHits.Find(Plot(new LinePlotter(), [], "Success"), 1, 1));
    }

    [TestMethod]
    public void TooltipHasTheRealValueOfAPointOnTheEdge()
    {
        var plot = Plot(new LinePlotter(), [Line(Uneven)], "Prediction");

        var text = LineTooltip.Create(plot, new LineHit(0, 0));

        Assert.AreEqual(
            ("stage 1, 10x10", "Training time: 1.0 s", "Prediction: -150.0%", "10 episodes"),
            (text.Stage, text.Horizontal, text.Vertical, text.Episodes));
    }

    /// <summary>The table of requirement 13.</summary>
    [TestMethod]
    [DataRow("Success", 2)]
    [DataRow("Found exits", 1)]
    [DataRow("Caught", 1)]
    [DataRow("Turn limit", 1)]
    [DataRow("Average steps", 1)]
    [DataRow("Average reward", 2)]
    [DataRow("Randomness", 2)]
    [DataRow("Prediction", 2)]
    public void JointTrainingHasALineForEverySideOrOne(string name, int count)
    {
        var trainings = new TrainingSet();
        trainings.Add(3, "Both", BothSides, BothSides);
        var value = TrainingValue.All.Single(value => value.Name == name);

        var lines = ChartLine.GetAll(trainings, value);
        Assert.AreSequenceEqual(
            count == 2 ? ["Both, id 3, hero", "Both, id 3, enemies"] : ["Both, id 3"], lines.Select(line => line.FullName));
        Assert.IsFalse(lines[0].IsDashed);

        trainings.Remove(trainings.Items[0], ActorSides.Hero);
        var left = ChartLine.GetAll(trainings, value).Single();
        Assert.IsTrue(left.IsDashed);
        Assert.AreEqual(lines[0].Color, left.Color);

        trainings.Remove(trainings.Items[0], ActorSides.Enemy);
        Assert.IsEmpty(trainings.Items);
    }

    [TestMethod]
    public void TrainingsKeepTheirColoursAndTheEleventhIsRefused()
    {
        var trainings = new TrainingSet();
        for (var id = 1; id <= 11; id++)
        {
            trainings.Add(id);
        }

        Assert.HasCount(10, trainings.Items);
        trainings.Remove(trainings.Items[2]);
        trainings.Add(12);

        Assert.AreSequenceEqual([0, 1, 3, 4, 5, 6, 7, 8, 9, 2], trainings.Items.Select(training => training.Color));
    }

    [TestMethod]
    public void OnlyNewPointsAreAddedAndARefreshReplacesThem()
    {
        var training = new ShownTraining(3, 0);
        var running = TestData.CreateTraining(3, TrainingStates.Running);
        training.Take(running, [ChartData.Point(1, 1), ChartData.Point(2, 1)], 0);
        var points = training.Points;

        training.Take(running, [], 2);
        Assert.AreSame(points, training.Points);
        training.Take(running with { State = TrainingStates.Completed }, [ChartData.Point(3, 1)], 2);
        Assert.AreSequenceEqual([1, 2, 3], training.Points.Select(point => point.Number));
        Assert.IsTrue(training.IsComplete);

        training.ReadAgain();
        Assert.AreEqual(0, training.LastNumber);
        Assert.HasCount(3, training.Points);
        training.Take(running, [ChartData.Point(1, 1)], 0);
        Assert.HasCount(1, training.Points);
    }

    private static ChartLine Line(IReadOnlyList<TrainingPointDto> points, long id = 1) => new()
    {
        Key = $"{id}",
        ShortName = $"id {id}",
        FullName = $"id {id}",
        Color = 0,
        IsDashed = false,
        Side = ActorSides.Hero,
        Points = points,
        Stages = [TestData.CreateStage(1), TestData.CreateStage(2)],
    };

    private static LinePlot Plot(
        LinePlotter plotter, IReadOnlyList<ChartLine> lines, string value, TrainingAxis? axis = null) =>
        plotter.Plot(lines, axis ?? TrainingAxis.Time, TrainingValue.All.Single(item => item.Name == value), Width);
}
