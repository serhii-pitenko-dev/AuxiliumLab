using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Features.Training.Experiments;
using AiSandBox.UI.Web.Features.Training.List;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Requirements 14 and 15 of spec 0022: the list of experiments, and the experiment of a training.</summary>
[TestClass]
public sealed class ExperimentsPageTests
{
    private List<ExperimentSummaryDto> list = [];

    [TestMethod]
    public async Task ListIsPolledAndARowOpensItsExperiment()
    {
        await using var context = CreateContext();
        list =
        [
            Create(7, new ExperimentStatusDto("Queued", 2, 2, 0, 0, 0)),
            Create(3, new ExperimentStatusDto("Running", 4, 3, 2, 1, 1)) with
            {
                VaryingSettings = [VaryingSettings.ExitReward, VaryingSettings.BlockSharePercent],
            },
        ];
        var page = context.RenderPage<ExperimentsPage>();

        var rows = page.GetRows(".mud-table");
        Assert.AreSequenceEqual(["Experiment 7", "Hero speed", "2", "Queued, 0 of 2 ended"], rows[0][..4]);
        Assert.AreSequenceEqual(
            ["Experiment 3", "Plus: reward for the exit; Block share, %", "4", "Running, 2 of 3 ended, 1 failed, 1 deleted"],
            rows[1][..4]);
        Assert.Contains("2026", rows[1][4]);

        list[1] = list[1] with { Status = new ExperimentStatusDto("Ended", 4, 3, 3, 1, 1) };
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual(
            "Ended, 3 of 3 ended, 1 failed, 1 deleted", page.GetRows(".mud-table")[1][3]));

        page.FindAll(".mud-table tbody tr")[1].Click();
        Assert.EndsWith("/experiments/3", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    /// <summary>For the keyboard.</summary>
    [TestMethod]
    public async Task NameIsALink()
    {
        await using var context = CreateContext();
        list = [Create(7, new ExperimentStatusDto("Queued", 2, 2, 0, 0, 0))];

        var page = context.RenderPage<ExperimentsPage>();

        Assert.AreEqual("/experiments/7", page.Find(".mud-table tbody a").GetAttribute("href"));
    }

    [TestMethod]
    public async Task EmptyListSaysHowToFillIt()
    {
        await using var context = CreateContext();

        var page = context.RenderPage<ExperimentsPage>();

        page.WaitForAssertion(() => Assert.Contains("There are no experiments yet.", page.Markup));
        Assert.AreEqual(Routes.StartTraining, page.Find(".mud-table a").GetAttribute("href"));
    }

    [TestMethod]
    public async Task PageThatHasBecomeEmptyGoesToTheLastOne()
    {
        await using var context = CreateContext();
        list = [.. Enumerable.Range(1, 45).Reverse().Select(id => Create(id, new ExperimentStatusDto("Ended", 2, 2, 2, 0, 0)))];
        var page = context.RenderPage<ExperimentsPage>();
        Assert.HasCount(20, page.GetRows(".mud-table"));

        page.Find("[aria-label='Page 3']").Click();
        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(".mud-table")));

        list = list[..21];
        await context.AdvanceAsync(page, 5);

        page.WaitForAssertion(() => Assert.AreEqual("Experiment 25", page.GetRows(".mud-table").Single()[0]));
        Assert.AreSequenceEqual(
            ["experiments 0 20", "experiments 40 20", "experiments 40 20", "experiments 20 20"], context.Api.Calls);
    }

    /// <summary>A refusal is reported once, and the rows stay.</summary>
    [TestMethod]
    public async Task FailedReadKeepsTheLastRows()
    {
        await using var context = CreateContext();
        list = [Create(7, new ExperimentStatusDto("Queued", 2, 2, 0, 0, 0))];
        var page = context.RenderPage<ExperimentsPage>();
        context.Api.Experiments = (_, _, _) => throw new ApiException(ErrorCodes.Unexpected, 500);

        await context.AdvanceAsync(page, 10);

        page.WaitForAssertion(() => Assert.HasCount(3, context.Api.Calls));
        Assert.AreEqual(ErrorCodes.Unexpected, context.History.Entries.Single().Code);
        Assert.AreEqual("Experiment 7", page.GetRows(".mud-table").Single()[0]);
    }

    /// <summary>The number is the saved one, also when the training has another name by now.</summary>
    [TestMethod]
    public async Task TrainingsLinkToTheirExperiment()
    {
        await using var context = new UiTestContext();
        TrainingSummaryDto[] trainings =
            [CreateTraining(12) with { Name = "Trial v2", Experiment = new TrainingExperimentDto(7, "Exits", 10) }, CreateTraining(11)];
        context.Api.Trainings = (_, _, _) => Task.FromResult(new PagedListDto<TrainingSummaryDto>(trainings, 2));

        var page = context.RenderPage<TrainingsPage>();

        var column = page.FindAll(".mud-table thead th").Select(head => head.TextContent.Trim()).ToList().IndexOf("Experiment");
        var rows = page.GetRows(".mud-table");
        Assert.AreEqual("Exits, variant 10", rows[0][column]);
        Assert.AreEqual("", rows[1][column]);
        Assert.HasCount(1, page.FindAll(".mud-table tbody a[href='/experiments/7']"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PageOfATrainingLinksToItsExperiment(bool hasExperiment)
    {
        await using var context = new UiTestContext();
        var training = TestData.CreateTraining(3, TrainingStates.Completed) with
        {
            Experiment = hasExperiment ? new TrainingExperimentDto(7, "Exits", 2) : null,
        };
        context.Api.Training = (_, _) => Task.FromResult(training);

        var page = context.RenderPage<TrainingPage>((nameof(TrainingPage.Id), 3L));

        Assert.AreSequenceEqual(
            hasExperiment ? ["Exits, variant 2"] : Array.Empty<string>(),
            page.FindAll("a[href='/experiments/7']").Select(link => link.TextContent));
        Assert.AreEqual(hasExperiment, page.Markup.Contains("Experiment:", StringComparison.Ordinal));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Experiments = (skip, take, _) => Task.FromResult(
            new PagedListDto<ExperimentSummaryDto>([.. list.Skip(skip).Take(take)], list.Count));
        return context;
    }

    private static ExperimentSummaryDto Create(long id, ExperimentStatusDto status) => new()
    {
        Id = id,
        Name = $"Experiment {id}",
        VaryingSettings = [VaryingSettings.ActorSpeed],
        Created = TestData.Now,
        Status = status,
    };

    private static TrainingSummaryDto CreateTraining(long id) => new()
    {
        Id = id,
        Name = $"Training {id}",
        Experiment = null,
        State = TrainingStates.Queued,
        Sides = [ActorSides.Hero],
        CurrentStage = null,
        Created = TestData.Now,
        RunningSeconds = 0,
        Points = 0,
        Queue = null,
    };
}
