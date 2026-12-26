using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0019, requirement 9: late answers, the end of a training, what is gone, failures, and what is drawn again.</summary>
[TestClass]
public sealed class ChartsReadingTests : ChartsPageTestBase
{
    /// <summary>An answer that does not obey its token comes after everything that the user has done meanwhile.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AnswerForATrainingFromBeforeItWasAddedAgainIsDropped(bool obeysItsToken)
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var late = HoldPointsAfter1(context, obeysItsToken);
        await context.AdvanceAsync(page, 5);
        Assert.AreEqual("points 3 after 1", context.Api.Calls[^1]);

        page.Find("[aria-label^='Remove PPO']").Click();
        await AddAsync(page, "Training 3, hero");
        await page.InvokeAsync(() => late.TrySetResult([ChartData.Point(2, 0)]));

        page.WaitForAssertion(() => Assert.AreEqual("points 3 after 0", context.Api.Calls[^1]));
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M780 156"], GetPaths(page)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RefreshDuringAReadBeginsAnewAndHasEveryPointOnce(bool obeysItsToken)
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var late = HoldPointsAfter1(context, obeysItsToken);
        await context.AdvanceAsync(page, 5);

        Points[3].Add(ChartData.Point(2, 10));
        page.Click("Refresh");
        if (!obeysItsToken)
        {
            Assert.AreSequenceEqual(["M780 156"], GetPaths(page));
        }

        await page.InvokeAsync(() => late.TrySetResult([ChartData.Point(2, 10)]));

        page.WaitForAssertion(() => Assert.AreEqual("points 3 after 0", context.Api.Calls[^1]));
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M428 156L780 20"], GetPaths(page)));
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Refresh").IsDisabled()));
        await context.AdvanceAsync(page, 5);
        Assert.AreEqual("points 3 after 2", context.Api.Calls[^1]);
        Assert.AreSequenceEqual(["M428 156L780 20"], GetPaths(page));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task NothingIsSaidOrReadAfterThePageIsLeft(bool isGone)
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var late = HoldPointsAfter1(context, obeysItsToken: false);
        await context.AdvanceAsync(page, 5);
        var calls = context.Api.Calls.Count;

        await context.DisposeComponentsAsync();
        if (isGone)
        {
            late.SetException(new ApiException(ErrorCodes.TrainingNotFound, 404));
        }
        else
        {
            late.SetResult([ChartData.Point(2, 5)]);
        }

        context.Clock.Advance(TimeSpan.FromSeconds(30));

        Assert.HasCount(calls, context.Api.Calls);
        Assert.IsEmpty(context.History.Entries);
    }

    /// <summary>The training ends after its state was read as running: with its last point in this read or only in the next one.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LastPointOfATrainingThatEndsDuringTheReadIsThereOnce(bool isInThisRead)
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var saved = context.Api.Points!;
        context.Api.Points = async (id, after, token) =>
        {
            var before = await saved(id, after, token);
            if (Trainings[3].State == TrainingStates.Running)
            {
                Points[3].Add(ChartData.Point(2, 10));
                Trainings[3] = Trainings[3] with { State = TrainingStates.Completed };
            }

            return isInThisRead ? await saved(id, after, token) : before;
        };

        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            [isInThisRead ? "M428 156L780 20" : "M780 156"], GetPaths(page)));
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M428 156L780 20"], GetPaths(page)));

        Assert.AreEqual(isInThisRead ? "points 3 after 2" : "points 3 after 1", context.Api.Calls[^1]);
        var calls = context.Api.Calls.Count;
        await context.AdvanceAsync(page, 30);
        Assert.HasCount(calls, context.Api.Calls);
    }

    /// <summary>Deleted before its state is read, or between its state and its points.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OnlyTheDeletedOneOfThreeTrainingsDisappears(bool isStateMissing)
    {
        await using var context = CreateContext();
        var page = await OpenThreeAsync(context);

        Points[3].Add(ChartData.Point(2, 10));
        if (isStateMissing)
        {
            Trainings.Remove(4);
        }
        else
        {
            var saved = context.Api.Points!;
            context.Api.Points = (id, after, token) =>
                id == 4 ? throw new ApiException(ErrorCodes.TrainingNotFound, 404) : saved(id, after, token);
        }

        await context.AdvanceAsync(page, 6);

        // The new point of another one comes in the same round.
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M428 156L780 20", "M428 292"], GetPaths(page)));
        Assert.AreSequenceEqual(["#257de0", "#00b894"], GetColors(page));
        await context.AdvanceAsync(page, 20);
        Assert.AreEqual("Training 4 no longer exists. It is taken out of the charts.", context.History.Entries.Single().Text);
        Assert.DoesNotContain("training 4", context.Api.Calls.TakeLast(4));
    }

    [TestMethod]
    [DataRow(503)]
    [DataRow(500)]
    public async Task FailureOfOneOfThreeTrainingsKeepsItsLineAndTheOthersGrow(int status)
    {
        await using var context = CreateContext();
        var page = await OpenThreeAsync(context);
        var available = context.Api.Training!;
        context.Api.Training = (id, token) => id == 4
            ? throw (status == 503 ? TestData.NotReady() : new ApiException("Broken", 500))
            : available(id, token);

        Points[3].Add(ChartData.Point(2, 10));
        Points[4].Add(ChartData.Point(2, 10));
        // The first round after the failure ends with the retries after 1, 2 and 4 seconds.
        await context.AdvanceAsync(page, 14);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M428 156L780 20", "M428 237.6", "M428 292"], GetPaths(page)));

        context.Api.Training = available;
        await context.AdvanceAsync(page, 14);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            ["M428 156L780 20", "M428 237.6L780 20", "M428 292"], GetPaths(page)));
        Assert.IsEmpty(context.History.Entries.Where(entry => entry.Text.Contains("longer", StringComparison.Ordinal)));
    }

    /// <summary>The training that has ended gives the axis its length.</summary>
    [TestMethod]
    public async Task NewPointDrawsOnlyItsOwnLineAgain()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Completed, ChartData.Point(1, 10), ChartData.Point(4, 10));
        var page = Open(context, "?training=3");
        await AddAsync(page, "Training 4, hero");
        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));
        var (growing, ended) = (page.FindComponents<LinePath>()[0], page.FindComponents<LinePath>()[1]);
        var grid = page.FindComponent<ChartGrid>();
        var before = (growing.RenderCount, ended.RenderCount, grid.RenderCount);

        await context.AdvanceAsync(page, 10);
        Assert.AreEqual(before, (growing.RenderCount, ended.RenderCount, grid.RenderCount));

        Points[3].Add(ChartData.Point(2, 10));
        await context.AdvanceAsync(page, 6);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M252 156L428 20", "M252 20L780 20"], GetPaths(page)));
        Assert.AreEqual(
            (before.Item1 + 1, before.Item2, before.Item3), (growing.RenderCount, ended.RenderCount, grid.RenderCount));
    }

    /// <summary>When the answer does not know the removed series any more, nothing is said about it.</summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task AnswerForASeriesFromBeforeItWasRemovedDoesNotBringItBack(bool isAddedAgain, bool isInTheAnswer)
    {
        await using var context = CreateContext();
        Series.AddRange([ChartData.Series(5, 10, 10), ChartData.Series(6), ChartData.Series(7, 30, 30)]);
        var page = Open(context, "?series=5&series=6&series=7");
        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));
        var old = new SeriesComparisonDto(true, [.. Series.Skip(isInTheAnswer ? 0 : 1).Select(ChartData.Figures)], []);
        var available = context.Api.Figures!;
        var late = new TaskCompletionSource<SeriesComparisonDto>();
        context.Api.Figures = (_, _) => late.Task;
        page.Click("Refresh");

        page.Find("[aria-label^='Remove Series 5']").Click();
        context.Api.Figures = available;
        if (isAddedAgain)
        {
            // What the late answer does not know.
            Series[0] = Series[0] with { Width = 40 };
            page.Click("Add series");
            page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs("Series 5")));
            await page.GetInput("Series 5").ChangeAsync(true);
            page.ClickDialog("Add");
        }

        await page.InvokeAsync(() => late.SetResult(old));

        string[] groups = isAddedAgain ? ["20x20", "40x10", "30x30"] : ["20x20", "30x30"];
        page.WaitForAssertion(() => Assert.AreSequenceEqual(groups, GetTexts(page, ".chart-group-name")));
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Refresh").IsDisabled()));
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    public async Task UnavailableServerKeepsTheBars()
    {
        await using var context = CreateContext();
        Series.AddRange([ChartData.Series(5, 10, 10), ChartData.Series(6)]);
        var page = Open(context, "?series=5&series=6");
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
        var available = context.Api.Figures;
        context.Api.Figures = (_, _) => throw TestData.NotReady();

        page.Click("Refresh");
        await context.AdvanceAsync(page, 20);
        Assert.HasCount(2, page.FindAll(".chart-bar"));

        Series.RemoveAt(0);
        context.Api.Figures = available;
        await context.AdvanceAsync(page, 6);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["20x20"], GetTexts(page, ".chart-group-name")));
        Assert.HasCount(1, context.History.Entries.Where(
            entry => entry.Text == "Series 5 no longer exists. It is taken out of the charts."));
    }

    [TestMethod]
    public async Task MovingThePointerDrawsNoBar()
    {
        await using var context = CreateContext();
        Series.AddRange([ChartData.Series(5, 10, 10), ChartData.Series(6)]);
        var page = Open(context, "?series=5&series=6");
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
        // The count of a component has those of its parts in it.
        var (chart, pointer) = (page.FindComponent<BarChart>(), page.FindComponent<BarPointer>());
        var before = chart.RenderCount - pointer.RenderCount;

        // Two bars of 50 and two gaps of 302 pixels: the middles are 252 and 604.
        await MoveAsync(page, 252, 40);
        Assert.StartsWith("Series 5", GetTexts(page, ".chart-tooltip").Single());
        await MoveAsync(page, 604, 40);
        Assert.StartsWith("Series 6", GetTexts(page, ".chart-tooltip").Single());
        await MoveAsync(page, 428, 40);
        Assert.IsEmpty(page.FindAll(".chart-tooltip"));

        Assert.AreEqual(before, chart.RenderCount - pointer.RenderCount);
    }

    /// <summary>Running, with one point after a second: 50%, 20% and 0% success.</summary>
    private async Task<IRenderedComponent<MainLayout>> OpenThreeAsync(UiTestContext context)
    {
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Running, ChartData.Point(1, 2));
        AddTraining(5, TrainingStates.Running, ChartData.Point(1, 0));
        var page = Open(context, "?training=3");
        await AddAsync(page, "Training 4, hero");
        await AddAsync(page, "Training 5, hero");
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M780 156", "M780 237.6", "M780 292"], GetPaths(page)));
        return page;
    }

    /// <summary>From now on the read of the points after the first one waits.</summary>
    private static TaskCompletionSource<IReadOnlyList<TrainingPointDto>> HoldPointsAfter1(UiTestContext context, bool obeysItsToken)
    {
        var late = new TaskCompletionSource<IReadOnlyList<TrainingPointDto>>();
        var now = context.Api.Points!;
        context.Api.Points = (id, after, token) => after != 1 ? now(id, after, token)
            : obeysItsToken ? late.Task.WaitAsync(token) : late.Task;
        return late;
    }
}
