using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Statistics.Charts;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0019: what is added and removed, the limits, the axes, and what <i>Show chart</i> opens.</summary>
[TestClass]
public sealed class ChartsChoiceTests : ChartsPageTestBase
{
    /// <summary>A joint training counts once, for as long as one of its lines is there.</summary>
    [TestMethod]
    public async Task EleventhTrainingHasRoomOnlyWhenBothSidesOfAnotherAreRemoved()
    {
        await using var context = CreateContext();
        for (var id = 1; id <= 11; id++)
        {
            AddTraining(id, TrainingStates.Completed, ChartData.Point(1, id == 11 ? 0 : 5));
        }

        MakeJoint(10, ChartData.Point(1, 5) with { Catches = 1, TurnLimits = 4 }, ChartData.Point(2, 10));
        var page = Open(context, "?training=1");
        OpenDialog(page);
        foreach (var id in Enumerable.Range(2, 8))
        {
            await page.GetInput($"Training {id}, hero").ChangeAsync(true);
        }

        Assert.Contains("1 more training can be added.", page.Find(".mud-dialog").TextContent);
        await page.GetInput("Training 10, hero").ChangeAsync(true);
        Assert.Contains("0 more trainings can be added.", page.Find(".mud-dialog").TextContent);
        Assert.IsTrue(page.GetInput("Training 11, hero").IsDisabled());
        await page.GetInput("Training 10, enemies").ChangeAsync(true);
        page.ClickDialog("Add");
        page.WaitForAssertion(() => Assert.HasCount(11, GetPaths(page)));
        Assert.Contains("10 of at most 10 trainings", page.Markup);
        var both = GetPaths(page)[^2..];
        // 50% and 100% of the hero, 10% and 0% of the enemies.
        Assert.AreSequenceEqual(["M428 156L780 20", "M428 264.8L780 292"], both);

        page.Find("[aria-label$=', id 10, hero']").Click();
        Assert.AreSequenceEqual([both[1]], GetPaths(page)[9..]);
        OpenDialog(page);
        Assert.IsTrue(page.GetInput("Training 11, hero").IsDisabled());
        Assert.IsFalse(page.GetInput("Training 10, hero").IsDisabled());
        page.ClickDialog("Back");

        page.Find("[aria-label$=', id 10, enemies']").Click();
        Assert.HasCount(9, GetPaths(page));
        await AddAsync(page, "Training 11, hero");
        page.WaitForAssertion(() => Assert.HasCount(10, GetPaths(page)));
        // The last of the colours is free again.
        Assert.AreEqual("#9c4a00", GetColors(page)[^1]);

        page.Find("[aria-label$=', id 11, hero']").Click();
        await AddAsync(page, "Training 10, enemies");
        page.WaitForAssertion(() => Assert.AreSequenceEqual([both[1]], GetPaths(page)[9..]));
    }

    [TestMethod]
    public void TicksOfTheDialogCountEveryTrainingOnce()
    {
        var shown = new TrainingSet();
        foreach (var id in Enumerable.Range(1, 8))
        {
            shown.Add(id);
        }

        shown.Add(9, "Both", [ActorSides.Hero, ActorSides.Enemy], [ActorSides.Enemy]);
        var choice = new TrainingChoice(shown);
        var (known, joint, other) = (
            ChartData.Summary(9, TrainingStates.Completed, 1, ActorSides.Hero, ActorSides.Enemy),
            ChartData.Summary(10, TrainingStates.Running, 1, ActorSides.Hero, ActorSides.Enemy),
            ChartData.Summary(11, TrainingStates.Completed, 1));

        choice.Tick(joint, ActorSides.Enemy, isTicked: true);
        Assert.AreEqual(0, choice.Left);
        choice.Tick(other, ActorSides.Hero, isTicked: true);
        Assert.IsFalse(choice.IsTicked(11, ActorSides.Hero));
        // The other sides of trainings that count already.
        choice.Tick(joint, ActorSides.Hero, isTicked: true);
        choice.Tick(known, ActorSides.Hero, isTicked: true);
        Assert.IsFalse(choice.CanTick(known, ActorSides.Enemy));
        Assert.AreSequenceEqual([10L, 9L], choice.Ticked.Select(item => item.Training.Id));

        choice.Tick(joint, ActorSides.Enemy, isTicked: false);
        Assert.AreEqual(0, choice.Left);
        choice.Tick(joint, ActorSides.Hero, isTicked: false);
        Assert.AreEqual(1, choice.Left);
        Assert.IsTrue(choice.CanTick(other, ActorSides.Hero));
    }

    [TestMethod]
    [DataRow(0, TrainingStates.Completed, "no data recorded")]
    [DataRow(0, TrainingStates.Failed, "no data recorded")]
    [DataRow(0, TrainingStates.Queued, "no data yet")]
    [DataRow(0, TrainingStates.Running, "no data yet")]
    [DataRow(1, TrainingStates.Failed, null)]
    [DataRow(1, TrainingStates.Running, null)]
    public void TrainingWithoutPointsHasAReason(int points, string state, string? reason)
    {
        Assert.AreEqual(reason, TrainingChoice.GetReason(points, state));
        Assert.AreEqual(
            reason is null,
            new TrainingChoice(new TrainingSet()).CanTick(ChartData.Summary(1, state, points), ActorSides.Hero));
    }

    /// <summary>Spec 0021, AC-24: 0 is drawn, a missing value is left out, and a training without any is named with the reason.</summary>
    [TestMethod]
    public async Task CollisionsHaveALineOrAReason()
    {
        await using var context = CreateContext();
        const long many = 5_000_000_000;
        AddTraining(
            1,
            TrainingStates.Completed,
            ChartData.Point(1, 5) with { Collisions = new CollisionSumsDto(0, 5, 2 * many, many) },
            ChartData.Point(2, 10) with { Collisions = new CollisionSumsDto(50, 0, 0, 0) },
            ChartData.Point(3, 0) with { Collisions = new CollisionSumsDto(100, 5, many, 0) });
        AddTraining(2, TrainingStates.Completed, ChartData.Point(1, 5) with { Collisions = null });
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 10));
        MakeJoint(1, [.. Points[1]]);
        var page = Open(context, "?training=1");
        await AddAsync(page, "Training 2, hero");
        await AddAsync(page, "Training 3, hero");
        const string old = "No line for PPO 30x30 b20 r5 #2, id 2: not recorded, because it was played before this was counted.";

        // One line for both sides; the axis goes from 0 at 292 to 100% at 20.
        await ChooseAsync(page, 0, TrainingValue.BlockedSteps);
        page.WaitForAssertion(() => Assert.AreSequenceEqual([old], GetTexts(page, ".chart-not-drawn")));
        Assert.AreSequenceEqual([292.0, 156, 20], GetHeights(page));

        await ChooseAsync(page, 0, TrainingValue.WalkedIntoEnemy);
        Assert.AreSequenceEqual([20.0, 156], GetHeights(page));
        Assert.AreSequenceEqual(
            [old, "No line for PPO 30x30 b20 r5 #3, id 3: no caught episode."], GetTexts(page, ".chart-not-drawn"));

        await ChooseAsync(page, 0, TrainingValue.EnemiesInEachOthersWay);
        Assert.AreSequenceEqual([156.0, 292], GetHeights(page));

        page.Find("[aria-label$=', id 1, hero']").Click();
        Assert.AreSequenceEqual([156.0, 292], GetHeights(page));

        // Of the first line: the vertical places in M x y L x y x y.
        static double[] GetHeights(IRenderedComponent<MainLayout> page) =>
        [
            .. GetPaths(page)[0]!.Split([' ', 'M', 'L'], StringSplitOptions.RemoveEmptyEntries)
                .Where((_, index) => index % 2 == 1)
                .Select(text => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture)),
        ];
    }

    /// <summary>Spec 0021, requirement 43: the average time per episode is in no chart, on no axis. Nor is the time left.</summary>
    [TestMethod]
    public void NoChartOffersTheTimePerEpisode()
    {
        string[] offered =
        [
            .. TrainingAxis.All.Select(axis => axis.Name), .. TrainingValue.All.Select(value => value.Name),
            .. RunAxis.All.Select(axis => axis.Name), .. RunValue.All.Select(value => value.Name),
        ];

        Assert.Contains("Training time", offered);
        Assert.Contains("Average steps of won episodes", offered);
        Assert.IsEmpty(offered.Where(name => name != "Training time"
            && (name.Contains("time", StringComparison.OrdinalIgnoreCase)
                || name.Contains("per episode", StringComparison.OrdinalIgnoreCase)
                || name.Contains("second", StringComparison.OrdinalIgnoreCase))));
    }

    /// <summary>The place of a point is another one on every axis.</summary>
    [TestMethod]
    public async Task ChartsFollowTheAxisAndTheTrainingsAndLinesKeepTheirColours()
    {
        await using var context = CreateContext();
        AddTraining(1, TrainingStates.Completed, ChartData.Point(1, 5), ChartData.Point(2, 10) with { TotalEpisodes = 40 });
        AddTraining(2, TrainingStates.Completed, ChartData.Point(1, 0));
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 2));
        var page = Open(context, "?training=1");
        page.Click("Add chart");
        await ChooseAsync(page, 1, TrainingValue.Caught);
        await AddAsync(page, "Training 2, hero");
        await AddAsync(page, "Training 3, hero");

        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            ["M428 156L780 20", "M428 292", "M428 237.6", "M428 156L780 292", "M428 20", "M428 74.4"], GetPaths(page)));
        AssertColors("#257de0", "#f47230", "#00b894");

        await ChooseAxisAsync(page, TrainingAxis.Episodes);
        Assert.AreSequenceEqual(
            ["M252 156L780 20", "M252 292", "M252 237.6", "M252 156L780 292", "M252 20", "M252 74.4"], GetPaths(page));

        // The vertical axis of the first chart leaves the second one alone.
        await ChooseAsync(page, 0, TrainingValue.TurnLimit);
        Assert.AreSequenceEqual(
            ["M252 292L780 292", "M252 292", "M252 292", "M252 156L780 292", "M252 20", "M252 74.4"], GetPaths(page));

        page.Find("[aria-label$=', id 1, hero']").Click();
        Assert.AreSequenceEqual(["M780 292", "M780 292", "M780 20", "M780 74.4"], GetPaths(page));
        AssertColors("#f47230", "#00b894");

        await AddAsync(page, "Training 1, hero");
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M252 20", "M252 74.4", "M252 156L780 292"], GetPaths(page)[3..]));
        AssertColors("#f47230", "#00b894", "#257de0");

        void AssertColors(params string[] colors) => Assert.AreSequenceEqual([.. colors, .. colors], GetColors(page));
    }

    [TestMethod]
    public async Task BothKindsKeepTheirChoicesUntilANewVisit()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 3), ChartData.Point(2, 3));
        Series.AddRange([ChartData.Series(5, 10, 10), ChartData.Series(6)]);
        var page = Open(context, "?series=5&series=6");
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
        page.Click("Add chart");
        await ChooseAxisAsync(page, RunAxis.VisionRadius);
        await ChooseAsync(page, 1, RunValue.Caught);
        Assert.AreSequenceEqual(["33.3%", "33.3%", "44.4%", "44.4%"], GetTexts(page, ".chart-bar-value"));

        await ShowAsync(page, ChartKind.Trainings);
        // Its own charts and axes.
        Assert.HasCount(1, page.FindAll(".chart-panel"));
        await AddAsync(page, "Training 3, hero");
        await ChooseAxisAsync(page, TrainingAxis.Steps);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["Steps"], GetTexts(page, ".chart-axis-name")));

        await ShowAsync(page, ChartKind.Runs);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            ["33.3%", "33.3%", "44.4%", "44.4%"], GetTexts(page, ".chart-bar-value")));
        Assert.AreSequenceEqual(["Vision radius of the hero", "Vision radius of the hero"], GetTexts(page, ".chart-axis-name"));
        await ShowAsync(page, ChartKind.Trainings);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["Steps"], GetTexts(page, ".chart-axis-name")));
        Assert.HasCount(1, GetPaths(page));

        await page.InvokeAsync(() => context.Services.GetRequiredService<NavigationManager>().NavigateTo("/charts?series=6"));
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["Map size"], GetTexts(page, ".chart-axis-name")));
        Assert.HasCount(1, page.FindAll(".chart-bar"));
        await ShowAsync(page, ChartKind.Trainings);
        Assert.Contains("No training is added yet.", page.Markup);
    }

    [TestMethod]
    public async Task ThirtySeriesAreTheMostThatCanBeAdded()
    {
        await using var context = CreateContext();
        Series.AddRange(Enumerable.Range(1, 32).Select(id => ChartData.Series(id)));
        var page = Open(context, "?" + string.Join('&', Enumerable.Range(4, 29).Select(id => $"series={id}")));
        page.WaitForAssertion(() => Assert.HasCount(29, page.FindAll(".chart-bar")));

        page.Click("Add series");
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs("Series 1")));
        await page.GetInput("Series 1").ChangeAsync(true);
        Assert.IsTrue(page.GetInput("Series 2").IsDisabled());
        await page.GetInput("Series 1").ChangeAsync(false);
        await page.GetInput("Series 2").ChangeAsync(true);
        Assert.IsTrue(page.GetInput("Series 1").IsDisabled());
        page.ClickDialog("Add");

        page.WaitForAssertion(() => Assert.HasCount(30, page.FindAll(".chart-bar")));
        Assert.Contains("30 of at most 30 series", page.Markup);
        page.Click("Add series");
        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Series 1").IsDisabled()));
        Assert.Contains("0 more series can be added.", page.Find(".mud-dialog").TextContent);
    }

    [TestMethod]
    public async Task ShowChartHasExactlyTheTickedSeries()
    {
        await using var context = CreateContext();
        Series.AddRange(Enumerable.Range(1, 5).Select(id => ChartData.Series(id)));
        var figures = context.RenderPage<SeriesFiguresPage>();
        foreach (var id in new[] { 4, 1, 3 })
        {
            await figures.GetInput($"Select series {id}").ChangeAsync(true);
        }

        await using var other = CreateContext();
        var page = Open(other, PressShowChart(context, figures));

        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));
        Assert.AreSequenceEqual(["Series 1: Random", "Series 3: Random", "Series 4: Random"], GetTexts(page, ".chart-item"));
        await ShowAsync(page, ChartKind.Trainings);
        Assert.IsEmpty(page.FindAll(".chart-item"));
    }

    [TestMethod]
    public async Task ShowChartHasBothSidesOfTheTraining()
    {
        await using var context = CreateContext();
        AddTraining(2, TrainingStates.Completed, ChartData.Point(1, 5));
        MakeJoint(3, ChartData.Point(1, 5));
        Trainings[3] = Trainings[3] with { Points = 1 };
        var training = context.RenderPage<TrainingPage>(("Id", 3L));

        await using var other = CreateContext();
        var page = Open(other, PressShowChart(context, training));

        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));
        Assert.AreSequenceEqual(
            ["PPO 30x30 b20 r5 #3, id 3, hero", "PPO 30x30 b20 r5 #3, id 3, enemies"], GetTexts(page, ".chart-item"));
        await ShowAsync(page, ChartKind.Runs);
        Assert.IsEmpty(page.FindAll(".chart-item"));
    }

    /// <returns>The query of the address that the button opens.</returns>
    private static string PressShowChart(UiTestContext context, IRenderedComponent<MainLayout> page)
    {
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Show chart").IsDisabled()));
        page.Click("Show chart");
        var address = new Uri(context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.AreEqual("/charts", address.AbsolutePath);
        return address.Query;
    }

    private static void OpenDialog(IRenderedComponent<MainLayout> page)
    {
        page.Click("Add trainings");
        page.WaitForAssertion(() => Assert.HasCount(10, page.GetRows(".mud-dialog")));
    }

    private void MakeJoint(long id, params TrainingPointDto[] saved)
    {
        AddTraining(id, TrainingStates.Completed, saved);
        Trainings[id] = Trainings[id] with
        {
            Sides = [ChartData.LearningSide(ActorSides.Hero), ChartData.LearningSide(ActorSides.Enemy)],
        };
    }
}
