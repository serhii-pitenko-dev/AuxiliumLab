using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, requirement 21 and AC-24: New training filled from an experiment.</summary>
[TestClass]
public sealed class StartSimilarExperimentTests
{
    private const string Stages = ".new-stages";

    private readonly List<StartExperimentDto> sent = [];
    private readonly List<StartTrainingDto> sentTrainings = [];

    /// <summary>
    /// The enemies learn against the hero. It had four variants, of which the second is deleted. The hero has a simple brain with a
    /// radius of 7, and models with 3 and 5.
    /// </summary>
    private ExperimentDto experiment = ExperimentData.Create(
        [VaryingSettings.ActorBrain, VaryingSettings.EnemyValue, VaryingSettings.EnemyCatchBonus],
        [
            (1, Create(11, Brains.TrainedModel, 3, 3, 1.25m, 0.5m)),
            (3, Create(13, "GoRight", null, 7, 2, 0)),
            (4, Create(14, Brains.TrainedModel, 5, 5, 0.75m, 1.5m)),
        ],
        4);

    /// <summary>With brains, models of different radii, decimals, a gap and typed numbers of enemies.</summary>
    [TestMethod]
    public async Task UnchangedCopySendsTheSameSettings()
    {
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));

        page.Click("Start 3 trainings");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.DoesNotContain("propose", string.Join(' ', context.Api.Calls));
        var (start, training) = (sent[0], sent[0].Training!);
        Assert.AreEqual(3, start.Variants);
        Assert.IsNull(start.Name);
        Assert.AreSequenceEqual(experiment.VaryingSettings, start.Settings!.Select(setting => setting!.Setting));
        Assert.AreSequenceEqual(
            [
                new VaryingBrainDto { Brain = Brains.TrainedModel, ModelId = 3 },
                new VaryingBrainDto { Brain = "GoRight" },
                new VaryingBrainDto { Brain = Brains.TrainedModel, ModelId = 5 },
            ],
            start.Settings![0]!.Brains!);
        Assert.AreSequenceEqual([1.25m, 2, 0.75m], start.Settings[1]!.Numbers!);
        Assert.AreSequenceEqual([0.5m, 0, 1.5m], start.Settings[2]!.Numbers!);
        Assert.AreSequenceEqual(
            [
                new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 300, MaxTurns = 111, WithEnemies = true },
                new StartTrainingStageDto
                {
                    Width = 40, Height = 40, Episodes = 700, MaxTurns = 800, WithEnemies = true, EnemyCount = 6,
                },
            ],
            training.Stages!);
        Assert.AreEqual(
            new StartTrainingDto
            {
                Learns = "Enemies",
                BlockSharePercent = 11,
                ActorSpeed = 4,
                VisionRadius = 7,
                Enemies = new EnemySettingsDto { Way = "PercentOfCells", Distance = 6, Speed = 3, VisionRadius = 9 },
                EnemyRewards = new EnemyRewardsDto { CatchReward = 3.25m, ExitPenalty = -0.75m, Penalty = -2.5m, WallPenalty = -0.005m },
                ThresholdPercent = 77,
                Seed = -7,
            },
            training with { Stages = null });
    }

    /// <summary>A radius that varies has none at the model, and the common one is there when another brain is chosen.</summary>
    [TestMethod]
    public async Task VaryingRadiusHasNoValueAtAModel()
    {
        experiment = ExperimentData.Create(
            [VaryingSettings.ActorBrain, VaryingSettings.VisionRadius],
            [
                (1, Create(11, Brains.TrainedModel, 3, 3, 2, 0)),
                (2, Create(12, "GoRight", null, 7, 2, 0)),
                (3, Create(13, "Random", null, 4, 2, 0)),
            ]);
        await using var context = CreateContext();
        var page = Render(context);

        page.Click("Start 3 trainings");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual([null, 7, 4], sent[0].Settings![1]!.Numbers!);
        Assert.IsNull(sent[0].Training!.VisionRadius);
    }

    /// <summary>The next change must not take the row of the enemies away, and no proposal comes by itself.</summary>
    [TestMethod]
    public async Task RowsAndStagesStayAtTheNextChange()
    {
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));

        await page.GetInput("Hero speed").ChangeAsync("5");
        await context.AdvanceAsync(page, 5);
        page.Click("Start 3 trainings");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual(experiment.VaryingSettings, sent[0].Settings!.Select(setting => setting!.Setting));
        Assert.AreEqual(5, sent[0].Training!.ActorSpeed);
        Assert.AreSequenceEqual([111, 800], sent[0].Training!.Stages!.Select(stage => stage!.MaxTurns!.Value));
        Assert.DoesNotContain("propose", string.Join(' ', context.Api.Calls));
    }

    [TestMethod]
    public async Task OneThatIsLeftGivesItsOwnSettingsAndNoSwitch()
    {
        experiment = ExperimentData.Create(experiment.VaryingSettings.ToArray(), [(4, experiment.Variants[2].Training)], 4);
        await using var context = CreateContext();
        var page = Render(context);

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sentTrainings));
        Assert.IsEmpty(sent);
        var training = sentTrainings[0];
        Assert.AreEqual((Brains.TrainedModel, 5L), (training.Brain, training.ModelId));
        Assert.AreEqual((0.75m, 1.5m), (training.Enemies!.Value, training.EnemyRewards!.CatchBonus));
        Assert.AreEqual(6, training.Stages![1]!.EnemyCount);
    }

    /// <summary>Only the cell of the deleted model has to be filled.</summary>
    [TestMethod]
    public async Task DeletedModelIsMarkedInItsOwnCell()
    {
        experiment = experiment with
        {
            Variants =
            [
                experiment.Variants[0] with
                {
                    Training = experiment.Variants[0].Training with { ModelDeleted = true, ModelName = "Scout" },
                },
                .. experiment.Variants.Skip(1),
            ],
        };
        var form = new TrainingForm(
            TestData.Options, TestData.ProposedStages, new CommandSender(new FakeApi(), TimeProvider.System));

        var remarks = form.FillWith(experiment);

        Assert.AreSequenceEqual(["Variant 1: The model Scout of the hero is deleted. Choose another brain."], remarks);
        var cells = form.Variants.Find(VaryingSettings.ActorBrain)!.Cells;
        Assert.AreSequenceEqual(
            [new BrainChoice(Brain: null), new BrainChoice("GoRight"), new BrainChoice(Brains.TrainedModel, 5)],
            cells.Select(cell => cell.Brain));

        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.Contains("Variant 1: The model Scout of the hero is deleted.", page.Markup));
        page.Click("Start 3 trainings");
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    [DataRow("8")]
    [DataRow("x")]
    public async Task ExperimentThatIsNotThereGivesANewForm(string id)
    {
        await using var context = CreateContext();
        context.Api.ProposedStages = (_, _) => Task.FromResult(TestData.ProposedStages);

        var page = Render(context, id);

        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.HasCount(1, page.FindAll("button").Where(button => button.TextContent.Trim() == "Start"));
    }

    private static TrainingDto Create(long id, string brain, long? model, int radius, decimal value, decimal bonus) =>
        TestData.CreateTraining(
            id,
            TrainingStates.Completed,
            TestData.CreateStage(1) with { EpisodesToPlay = 300, MaxTurns = 111, WithEnemies = true, EnemyCount = 2 },
            TestData.CreateStage(4) with { EpisodesToPlay = 700, WithEnemies = true, EnemyCount = 6, IsEnemyCountTyped = true }) with
        {
            Learns = "Enemies",
            BlockSharePercent = 11,
            ActorSpeed = 4,
            VisionRadius = radius,
            Brain = brain,
            ModelId = model,
            ModelName = model is null ? null : "Scout",
            Enemies = new EnemiesDto
            {
                Way = "PercentOfCells", Value = value, Count = null, Distance = 6, Speed = 3, VisionRadius = 9, Brain = null,
            },
            ExitReward = null,
            CaughtPenalty = null,
            Penalty = null,
            WallPenalty = null,
            EnemyRewards = new EnemyRewardsDto
            {
                CatchReward = 3.25m, CatchBonus = bonus, ExitPenalty = -0.75m, Penalty = -2.5m, WallPenalty = -0.005m,
            },
            ThresholdPercent = 77,
            Seed = -7,
        };

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>(
            [TestData.Model with { VisionRadius = 3 }, TestData.Model with { Id = 5, VisionRadius = 5 }, TestData.EnemyModel]);
        context.Api.Experiment = (id, _) =>
            id == 7 ? Task.FromResult(experiment) : throw new ApiException(ErrorCodes.ExperimentNotFound, 404);
        context.Api.StartExperiment = (start, _, _) =>
        {
            sent.Add(start);
            throw TestData.Refused("training.seed", "Enough for this test.");
        };
        context.Api.StartTraining = (start, _, _) =>
        {
            sentTrainings.Add(start);
            throw TestData.Refused("seed", "Enough for this test.");
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, string id = "7")
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo($"{Routes.StartTraining}?likeExperiment={id}");
        return context.RenderPage<StartTrainingPage>();
    }
}
