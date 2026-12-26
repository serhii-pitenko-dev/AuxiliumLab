using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>
/// The page with the trainings, points and completed series of a test. The browser does not say how wide it is, so a drawing has
/// 800 pixels: the field goes from x = 76 to 780 and from y = 292 up to 20.
/// </summary>
public abstract class ChartsPageTestBase
{
    private protected const string Html = "<b id=\"evil\">bold</b>";

    private protected Dictionary<long, TrainingDto> Trainings { get; } = [];

    private protected Dictionary<long, List<TrainingPointDto>> Points { get; } = [];

    private protected List<SeriesDto> Series { get; } = [];

    /// <summary>The ids of the series with an equal ready map.</summary>
    private protected IReadOnlyList<IReadOnlyList<long>> ReadyMapGroups { get; set; } = [];

    /// <summary>3 exits, 4 catches, 2 turn limits and 1 failed episode by default.</summary>
    private protected Func<SeriesDto, SeriesFiguresDto> Figures { get; set; } = ChartData.Figures;

    private protected static void AssertReason(IRenderedComponent<MainLayout> page, string? reason)
    {
        var button = page.GetButton("Show chart");
        Assert.AreEqual(reason is not null, button.IsDisabled());
        Assert.AreEqual(reason, button.ParentElement!.GetAttribute("title"));
    }

    private protected static IRenderedComponent<MainLayout> Open(UiTestContext context, string query)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo($"/charts{query}");
        return context.RenderPage<ChartsPage>();
    }

    private protected static string?[] GetPaths(IRenderedComponent<MainLayout> page) =>
        [.. page.FindAll(".chart-line").Select(line => line.GetAttribute("d"))];

    private protected static Task ShowAsync(IRenderedComponent<MainLayout> page, ChartKind kind) =>
        page.InvokeAsync(() => page.FindComponent<MudToggleGroup<ChartKind>>().Instance.ValueChanged.InvokeAsync(kind));

    private protected static Task ChooseAsync(IRenderedComponent<MainLayout> page, int chart, TrainingValue value) => page.InvokeAsync(
        () => page.FindComponents<MudSelect<TrainingValue>>()[chart].Instance.ValueChanged.InvokeAsync(value));

    private protected static Task ChooseAxisAsync(IRenderedComponent<MainLayout> page, TrainingAxis axis) =>
        page.InvokeAsync(() => page.FindComponent<MudSelect<TrainingAxis>>().Instance.ValueChanged.InvokeAsync(axis));

    private protected static Task ChooseAsync(IRenderedComponent<MainLayout> page, int chart, RunValue value) => page.InvokeAsync(
        () => page.FindComponents<MudSelect<RunValue>>()[chart].Instance.ValueChanged.InvokeAsync(value));

    private protected static Task ChooseAxisAsync(IRenderedComponent<MainLayout> page, RunAxis axis) =>
        page.InvokeAsync(() => page.FindComponent<MudSelect<RunAxis>>().Instance.ValueChanged.InvokeAsync(axis));

    private protected static Task MoveAsync(IRenderedComponent<MainLayout> page, double x, double y) => page.Find(".chart-pointer")
        .TriggerEventAsync("onpointermove", new PointerEventArgs { OffsetX = x, OffsetY = y });

    private protected static async Task AddAsync(IRenderedComponent<MainLayout> page, string line)
    {
        page.Click("Add trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs(line)));
        await page.GetInput(line).ChangeAsync(true);
        page.ClickDialog("Add");
    }

    /// <summary>Of the lines, in their order.</summary>
    private protected static string?[] GetColors(IRenderedComponent<MainLayout> page) =>
        [.. page.FindAll(".chart-line").Select(line => line.GetAttribute("stroke"))];

    /// <summary>The texts of all elements, with single spaces.</summary>
    private protected static string[] GetTexts(IRenderedComponent<MainLayout> page, string selector) =>
    [
        .. page.FindAll(selector).Select(
            item => string.Join(' ', item.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))),
    ];

    private protected void AddTraining(long id, string state, params TrainingPointDto[] saved)
    {
        Trainings[id] = TestData.CreateTraining(id, state);
        Points[id] = [.. saved];
    }

    private protected UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Training = (id, _) => Trainings.TryGetValue(id, out var training)
            ? Task.FromResult(training)
            : throw new ApiException(ErrorCodes.TrainingNotFound, 404);
        context.Api.Points = (id, after, _) =>
            Task.FromResult<IReadOnlyList<TrainingPointDto>>([.. Points[id].Where(point => point.Number > after)]);
        context.Api.Trainings = (skip, take, _) => Task.FromResult(new PagedListDto<TrainingSummaryDto>(
            [
                .. Trainings.Values.OrderByDescending(training => training.Id).Skip(skip).Take(take).Select(training =>
                    ChartData.Summary(training.Id, training.State, Points[training.Id].Count, [.. training.Sides.Select(side => side.Side)]) with
                    {
                        Name = training.Name,
                    }),
            ],
            Trainings.Count));
        context.Api.Series = (id, _) => Task.FromResult(Series.Find(item => item.Id == id) ?? throw TestData.SeriesNotFound());
        context.Api.Figures = (ids, _) => Task.FromResult(new SeriesComparisonDto(
            true,
            [.. ids.Select(id => Figures(Series.Find(item => item.Id == id) ?? throw TestData.SeriesNotFound()))],
            ReadyMapGroups));
        context.Api.FiguresList = (skip, take, _) => Task.FromResult(new PagedListDto<SeriesFiguresDto>(
            [.. Series.Skip(skip).Take(take).Select(Figures)], Series.Count));
        return context;
    }
}
