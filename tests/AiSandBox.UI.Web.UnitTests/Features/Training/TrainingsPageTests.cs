using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.List;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Requirement 20 of spec 0013, the list.</summary>
[TestClass]
public sealed class TrainingsPageTests
{
    private List<TrainingSummaryDto> list = [];

    [TestMethod]
    public async Task ListIsPolledAndARowOpensItsTraining()
    {
        await using var context = CreateContext();
        list =
        [
            Create(4, TrainingStates.Queued) with
            {
                Queue = new QueuePlaceDto(1, new QueueHolderDto(QueueHolderDto.Training, 3, "Mine", "Running")),
            },
            Create(3, TrainingStates.Running) with
            {
                CurrentStage = TestData.CreateStage(2, TrainingStageStates.Running, 4_100, 0.71),
            },
        ];
        var page = context.RenderPage<TrainingsPage>();

        var rows = page.GetRows(".mud-table");
        Assert.AreEqual("Queued Waiting for training Mine 1 before it in the queue", rows[0][2]);
        Assert.AreSequenceEqual(["—", "—"], rows[0][3..5]);
        Assert.AreSequenceEqual(["Training 3", "Running", "2. 20x20", "71.0%"], rows[1][1..5]);

        list[0] = list[1] with
        {
            Id = 4,
            Sides = [ActorSides.Enemy],
            CurrentStage = list[1].CurrentStage! with { FoundExitRate = 0.2, CaughtRate = 0.315 },
        };
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual("31.5% catches", page.GetRows(".mud-table")[0][4]));

        list[0] = list[0] with { Sides = [ActorSides.Hero, ActorSides.Enemy] };
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual("20.0% exits, 31.5% catches", page.GetRows(".mud-table")[0][4]));

        list[1] = list[1] with { State = TrainingStates.Completed };
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual("Completed", page.GetRows(".mud-table")[1][2]));

        page.FindAll(".mud-table tbody tr")[1].Click();
        Assert.EndsWith("/trainings/3", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    /// <summary>AC-10 of spec 0015: the number tells two stages of one size apart.</summary>
    [TestMethod]
    [DataRow(1, "1. 20x20")]
    [DataRow(2, "2. 20x20")]
    public async Task StageIsNamedByNumberAndSize(int number, string expected)
    {
        await using var context = CreateContext();
        list =
        [
            Create(3, TrainingStates.Running) with
            {
                CurrentStage = TestData.CreateStage(number, TrainingStageStates.Running) with { Width = 20, Height = 20 },
            },
        ];

        var page = context.RenderPage<TrainingsPage>();

        page.WaitForAssertion(() => Assert.AreEqual(expected, page.GetRows(".mud-table")[0][3]));
    }

    /// <summary>Spec 0021, requirement 11: the click does not open the training as well.</summary>
    [TestMethod]
    public async Task StartSimilarOpensTheFormOfANewTraining()
    {
        await using var context = CreateContext();
        list = [Create(3, TrainingStates.Running)];
        var page = context.RenderPage<TrainingsPage>();

        page.Click("Start similar");

        Assert.EndsWith("/trainings/start?like=3", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [TestMethod]
    public async Task EmptyListSaysHowToFillIt()
    {
        await using var context = CreateContext();

        var page = context.RenderPage<TrainingsPage>();

        page.WaitForAssertion(() => Assert.Contains("There are no trainings yet.", page.Markup));
    }

    [TestMethod]
    public async Task SecondPageIsRead()
    {
        await using var context = CreateContext();
        list = [.. Enumerable.Range(1, 25).Reverse().Select(id => Create(id, TrainingStates.Completed))];
        var page = context.RenderPage<TrainingsPage>();
        Assert.HasCount(20, page.GetRows(".mud-table"));

        page.Find("[aria-label='Page 2']").Click();

        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(".mud-table")));
        Assert.Contains("trainings 20 20", context.Api.Calls);
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Trainings = (skip, take, _) => Task.FromResult(
            new PagedListDto<TrainingSummaryDto>([.. list.Skip(skip).Take(take)], list.Count));
        return context;
    }

    private static TrainingSummaryDto Create(long id, string state) => new()
    {
        Id = id,
        Name = $"Training {id}",
        Experiment = null,
        State = state,
        Sides = [ActorSides.Hero],
        CurrentStage = null,
        Created = TestData.Now,
        RunningSeconds = 0,
        Points = 0,
        Queue = null,
    };
}
