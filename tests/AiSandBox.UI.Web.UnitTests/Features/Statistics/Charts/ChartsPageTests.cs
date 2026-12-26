using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Statistics.Charts;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0019, the page. The browser does not say how wide it is, so a drawing has 800 pixels.</summary>
[TestClass]
public sealed class ChartsPageTests
{
    private const string Html = "<b id=\"evil\">bold</b>";

    private readonly Dictionary<long, TrainingDto> trainings = [];
    private readonly Dictionary<long, List<TrainingPointDto>> points = [];
    private readonly List<SeriesDto> series = [];

    [TestMethod]
    public async Task PageStartsEmptyAndSaysSo()
    {
        await using var context = CreateContext();

        var page = Open(context, "");

        page.WaitForAssertion(() => Assert.Contains("No training is added yet.", page.Markup));
        Assert.HasCount(1, page.FindComponents<LineChart>());
        Assert.IsEmpty(page.FindAll("[aria-label='Remove chart']"));
        await ShowAsync(page, ChartKind.Runs);
        Assert.Contains("No series is added yet.", page.Markup);
        Assert.IsEmpty(context.Api.Calls);
    }

    [TestMethod]
    public async Task RunningTrainingIsPolledForNewPointsUntilItHasEnded()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5), ChartData.Point(2, 10));
        var page = Open(context, "?training=3");
        // One second is a half of the field of 704 pixels.
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M428 156L780 20"], GetPaths(page)));

        var renders = page.FindComponents<LineChart>().Single().RenderCount;
        await context.AdvanceAsync(page, 6);
        Assert.AreEqual("points 3 after 2", context.Api.Calls[^1]);
        Assert.AreEqual(renders, page.FindComponents<LineChart>().Single().RenderCount);

        points[3].AddRange([ChartData.Point(3, 0), ChartData.Point(4, 5)]);
        trainings[3] = trainings[3] with { State = TrainingStates.Completed };
        await context.AdvanceAsync(page, 6);
        page.WaitForAssertion(() => Assert.AreSequenceEqual(["M252 156L428 20L604 292L780 156"], GetPaths(page)));
        var calls = context.Api.Calls.Count;
        await context.AdvanceAsync(page, 30);
        Assert.HasCount(calls, context.Api.Calls);

        page.Click("Refresh");
        page.WaitForAssertion(() => Assert.AreEqual("points 3 after 0", context.Api.Calls[^1]));
        Assert.AreSequenceEqual(["M252 156L428 20L604 292L780 156"], GetPaths(page));
    }

    [TestMethod]
    public async Task LateAnswerDoesNotBringARemovedLineBack()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Completed, ChartData.Point(1, 10));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var late = new TaskCompletionSource<IReadOnlyList<TrainingPointDto>>();
        var now = context.Api.Points!;
        context.Api.Points = (id, after, token) => after == 1 ? late.Task : now(id, after, token);
        await context.AdvanceAsync(page, 5);

        page.Find("[aria-label^='Remove PPO']").Click();
        await page.InvokeAsync(() => late.SetResult([ChartData.Point(2, 5)]));
        await context.AdvanceAsync(page, 6);

        Assert.IsEmpty(GetPaths(page));
        Assert.Contains("No training is added yet.", page.Markup);
    }

    [TestMethod]
    public async Task GoneTrainingDisappearsWithOneMessageAndAnotherErrorKeepsTheLines()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Running, ChartData.Point(1, 10));
        var page = Open(context, "?training=3");
        await AddAsync(page, "Training 4, hero");
        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));
        var available = context.Api.Training;

        context.Api.Training = (_, _) => throw TestData.NotReady();
        await context.AdvanceAsync(page, 20);
        Assert.HasCount(2, GetPaths(page));
        Assert.IsEmpty(context.History.Entries.Where(entry => entry.Text.Contains("longer", StringComparison.Ordinal)));

        context.Api.Training = available;
        trainings.Remove(3);
        await context.AdvanceAsync(page, 10);
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        await context.AdvanceAsync(page, 10);
        Assert.HasCount(1, context.History.Entries.Where(
            entry => entry.Text == "Training 3 no longer exists. It is taken out of the charts."));
    }

    /// <summary>One that cannot be read does not stop the others.</summary>
    [TestMethod]
    public async Task FailureOfOneTrainingDoesNotStopTheOthers()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Running, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Running, ChartData.Point(1, 10));
        var available = context.Api.Training!;
        context.Api.Training = (id, token) => id == 3 ? throw new ApiException("Broken", 500) : available(id, token);
        var page = Open(context, "?training=3");
        await AddAsync(page, "Training 4, hero");

        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".chart-line[d^='M780']")));
        Assert.IsFalse(page.GetButton("Refresh").IsDisabled());
    }

    [TestMethod]
    public async Task DialogHasAReasonForEveryTrainingWithoutPointsAndAddsOneSide()
    {
        await using var context = CreateContext();
        AddTraining(1, TrainingStates.Completed);
        AddTraining(2, TrainingStates.Failed);
        AddTraining(3, TrainingStates.Queued);
        AddTraining(4, TrainingStates.Running);
        AddTraining(5, TrainingStates.Completed, ChartData.Point(1, 3, 1, ChartData.Side(ActorSides.Hero), ChartData.Side(ActorSides.Enemy)));
        trainings[5] = trainings[5] with
        {
            Sides = [ChartData.LearningSide(ActorSides.Hero), ChartData.LearningSide(ActorSides.Enemy)],
        };
        var page = Open(context, "");
        page.Click("Add trainings");
        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(".mud-dialog")));

        Assert.AreSequenceEqual(
            ["1", "0, no data yet", "0, no data yet", "0, no data recorded", "0, no data recorded"],
            page.GetRows(".mud-dialog").Select(row => row[^1]));
        Assert.IsTrue(page.GetInput("Training 4, hero").IsDisabled());
        await page.GetInput("Training 5, enemies").ChangeAsync(true);
        page.ClickDialog("Add");

        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        Assert.HasCount(1, page.FindAll(".chart-item"));
        Assert.Contains(", id 5, enemies", page.Find(".chart-legend").TextContent);

        // The other side comes from the points that are here already.
        await AddAsync(page, "Training 5, hero");
        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));
        Assert.AreSequenceEqual([null, "6 4"], page.FindAll(".chart-line").Select(line => line.GetAttribute("stroke-dasharray")));
    }

    [TestMethod]
    public async Task ChartsHaveTheirOwnVerticalAxisAndTheKindsKeepTheirSettings()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 3), ChartData.Point(2, 3));
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        for (var chart = 2; chart <= 6; chart++)
        {
            page.Click("Add chart");
        }

        Assert.IsTrue(page.GetButton("Add chart").IsDisabled());
        page.WaitForAssertion(() => Assert.HasCount(6, GetPaths(page)));
        await ChooseAsync(page, 1, TrainingValue.Caught);
        Assert.AreSequenceEqual(["M428 210.4L780 210.4", "M428 101.6L780 101.6"], GetPaths(page).Take(2));

        await ShowAsync(page, ChartKind.Runs);
        await ShowAsync(page, ChartKind.Trainings);
        page.WaitForAssertion(() => Assert.HasCount(6, GetPaths(page)));
        Assert.AreEqual("M428 101.6L780 101.6", GetPaths(page)[1]);

        await page.InvokeAsync(() => page.FindComponent<MudSelect<TrainingAxis>>().Instance.ValueChanged.InvokeAsync(TrainingAxis.Steps));
        Assert.HasCount(6, page.FindAll(".chart-axis-name").Where(name => name.TextContent == "Steps"));
        page.FindAll("[aria-label='Remove chart']")[0].Click();
        Assert.HasCount(5, GetPaths(page));
    }

    [TestMethod]
    public async Task TooltipNamesThePointAndMovingThePointerDrawsNoLine()
    {
        await using var context = CreateContext();
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 5), ChartData.Point(2, 10, 2));
        trainings[3] = trainings[3] with { Name = Html };
        var page = Open(context, "?training=3");
        page.WaitForAssertion(() => Assert.HasCount(1, GetPaths(page)));
        var (grid, line) = (page.FindComponent<ChartGrid>(), page.FindComponent<LinePath>());
        var before = (grid.RenderCount, line.RenderCount);

        await MoveAsync(page, 700, 40);

        Assert.AreSequenceEqual(
            ["", $"{Html}, id 3, hero", "stage 2, 20x20", "Training time: 2.0 s", "Success: 100.0%", "10 episodes"],
            page.GetRows(".chart-tooltip").Single());
        Assert.AreEqual(before, (grid.RenderCount, line.RenderCount));
        Assert.IsEmpty(page.FindAll("#evil"));
        await page.Find(".chart-pointer").TriggerEventAsync("onpointerleave", new PointerEventArgs());
        Assert.IsEmpty(page.FindAll(".chart-tooltip"));
    }

    [TestMethod]
    public async Task RunsAreReadOnceAndAGoneOneIsNamed()
    {
        await using var context = CreateContext();
        series.AddRange([ChartData.Series(5, 10, 10), ChartData.Series(6), ChartData.Series(7), ChartData.Series(8)]);
        series[3] = series[3] with { State = SeriesStates.Stopped };
        var page = Open(context, "?series=5&series=6&series=7&series=8");

        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));
        Assert.AreSequenceEqual(["10x10", "20x20"], page.FindAll(".chart-group-name").Select(name => name.TextContent));
        Assert.Contains("Series 8: only completed series", context.History.Entries.Single().Text);
        // Three bars of 50 and two gaps of 277 pixels.
        await MoveAsync(page, 239, 40);
        Assert.Contains("Series 5", page.Find(".chart-tooltip").TextContent);
        await context.AdvanceAsync(page, 30);
        Assert.HasCount(1, context.Api.Calls);

        series.RemoveAt(1);
        page.Click("Refresh");
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
        Assert.HasCount(1, context.History.Entries.Where(entry => entry.Text.StartsWith("Series 6 no longer", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ReadyMapIsNotDrawnWithTheShareOfBlocksAndIsBackAfterwards()
    {
        await using var context = CreateContext();
        series.AddRange(
        [
            ChartData.Series(5),
            ChartData.Series(6) with { BlockSharePercent = null, MapSource = new MapSourceDto(MapSourceDto.Json) },
        ]);
        var page = Open(context, "?series=5&series=6");
        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
        Assert.Contains("Generated and ready maps are together within a map size.", page.Find(".chart-warnings").TextContent);

        await ChooseAxisAsync(RunAxis.BlockShare);
        Assert.HasCount(1, page.FindAll(".chart-bar"));
        Assert.IsEmpty(page.FindAll(".chart-warnings"));
        Assert.Contains("series 6.", page.Find(".chart-not-drawn").TextContent);

        await ChooseAxisAsync(RunAxis.MapSize);
        Assert.HasCount(2, page.FindAll(".chart-bar"));

        Task ChooseAxisAsync(RunAxis axis) =>
            page.InvokeAsync(() => page.FindComponent<MudSelect<RunAxis>>().Instance.ValueChanged.InvokeAsync(axis));
    }

    [TestMethod]
    public async Task SeriesAreAddedWithTheDialog()
    {
        await using var context = CreateContext();
        series.AddRange([ChartData.Series(5), ChartData.Series(6)]);
        var page = Open(context, "?series=5");
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".chart-bar")));

        page.Click("Add series");
        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Series 5").IsDisabled()));
        Assert.Contains("29 more series can be added.", page.Find(".mud-dialog").TextContent);
        await page.GetInput("Series 6").ChangeAsync(true);
        page.ClickDialog("Add");

        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll(".chart-bar")));
    }

    [TestMethod]
    public async Task ShowChartOfSeriesFiguresOpensTheTickedOnes()
    {
        await using var context = CreateContext();
        series.AddRange(Enumerable.Range(1, 31).Select(id => ChartData.Series(id)));
        var page = context.RenderPage<SeriesFiguresPage>();
        AssertReason("Tick the series to show");

        // The first page has 30.
        foreach (var id in Enumerable.Range(1, 30))
        {
            await page.GetInput($"Select series {id}").ChangeAsync(true);
        }

        AssertReason(null);
        page.Click("Show chart");
        Assert.EndsWith(
            "/charts?" + string.Join('&', Enumerable.Range(1, 30).Select(id => $"series={id}")),
            context.Services.GetRequiredService<NavigationManager>().Uri);

        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(2));
        await page.GetInput("Select series 31").ChangeAsync(true);
        AssertReason("At most 30 series can be shown");

        void AssertReason(string? reason) => ChartsPageTests.AssertReason(page, reason);
    }

    [TestMethod]
    [DataRow(TrainingStates.Running, 0, "no data yet")]
    [DataRow(TrainingStates.Failed, 0, "no data recorded")]
    [DataRow(TrainingStates.Running, 1, null)]
    public async Task ShowChartOfATrainingOpensIt(string state, int count, string? reason)
    {
        await using var context = CreateContext();
        AddTraining(3, state);
        trainings[3] = trainings[3] with { Points = count };

        var page = context.RenderPage<TrainingPage>(("Id", 3L));

        page.WaitForAssertion(() => AssertReason(page, reason));
        if (reason is null)
        {
            page.Click("Show chart");
            Assert.EndsWith("/charts?training=3", context.Services.GetRequiredService<NavigationManager>().Uri);
        }
    }

    private static void AssertReason(IRenderedComponent<MainLayout> page, string? reason)
    {
        var button = page.GetButton("Show chart");
        Assert.AreEqual(reason is not null, button.IsDisabled());
        Assert.AreEqual(reason, button.ParentElement!.GetAttribute("title"));
    }

    private static IRenderedComponent<MainLayout> Open(UiTestContext context, string query)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo($"/charts{query}");
        return context.RenderPage<ChartsPage>();
    }

    private static string?[] GetPaths(IRenderedComponent<MainLayout> page) =>
        [.. page.FindAll(".chart-line").Select(line => line.GetAttribute("d"))];

    private static Task ShowAsync(IRenderedComponent<MainLayout> page, ChartKind kind) =>
        page.InvokeAsync(() => page.FindComponent<MudToggleGroup<ChartKind>>().Instance.ValueChanged.InvokeAsync(kind));

    private static Task ChooseAsync(IRenderedComponent<MainLayout> page, int chart, TrainingValue value) => page.InvokeAsync(
        () => page.FindComponents<MudSelect<TrainingValue>>()[chart].Instance.ValueChanged.InvokeAsync(value));

    private static Task MoveAsync(IRenderedComponent<MainLayout> page, double x, double y) => page.Find(".chart-pointer")
        .TriggerEventAsync("onpointermove", new PointerEventArgs { OffsetX = x, OffsetY = y });

    private static async Task AddAsync(IRenderedComponent<MainLayout> page, string line)
    {
        page.Click("Add trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs(line)));
        await page.GetInput(line).ChangeAsync(true);
        page.ClickDialog("Add");
    }

    private void AddTraining(long id, string state, params TrainingPointDto[] saved)
    {
        trainings[id] = TestData.CreateTraining(id, state);
        points[id] = [.. saved];
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Training = (id, _) => trainings.TryGetValue(id, out var training)
            ? Task.FromResult(training)
            : throw new ApiException(ErrorCodes.TrainingNotFound, 404);
        context.Api.Points = (id, after, _) =>
            Task.FromResult<IReadOnlyList<TrainingPointDto>>([.. points[id].Where(point => point.Number > after)]);
        context.Api.Trainings = (skip, take, _) => Task.FromResult(new PagedListDto<TrainingSummaryDto>(
            [
                .. trainings.Values.OrderByDescending(training => training.Id).Skip(skip).Take(take).Select(training =>
                    ChartData.Summary(training.Id, training.State, points[training.Id].Count, [.. training.Sides.Select(side => side.Side)])),
            ],
            trainings.Count));
        context.Api.Series = (id, _) => Task.FromResult(series.Find(item => item.Id == id) ?? throw TestData.SeriesNotFound());
        context.Api.Figures = (ids, _) => Task.FromResult(new SeriesComparisonDto(
            true,
            [.. ids.Select(id => ChartData.Figures(series.Find(item => item.Id == id) ?? throw TestData.SeriesNotFound()))],
            []));
        context.Api.FiguresList = (skip, take, _) => Task.FromResult(new PagedListDto<SeriesFiguresDto>(
            [.. series.Skip(skip).Take(take).Select(ChartData.Figures)], series.Count));
        return context;
    }
}
