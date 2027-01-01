using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>Spec 0021, requirements 11 and 32: Run and Start series filled from a series or from a stage of a training.</summary>
[TestClass]
public sealed class FilledFormsTests
{
    private static readonly EnemiesDto Enemies = new()
    {
        Way = "Per10x10BySide", Value = 2.5m, Count = 6, Distance = 7, Speed = 4, VisionRadius = 9, Brain = "TrainedModel", ModelId = 3,
        ModelName = TestData.EnemyModel.Name,
    };

    private readonly List<IEpisodeSettingsDto> sent = [];

    private SeriesDto series = TestData.CreateSeries(16, SeriesStates.Completed) with
    {
        Episodes = 77, Width = 31, Height = 21, BlockSharePercent = 13, MaxTurns = 432, ActorSpeed = 4, VisionRadius = 7,
        Brain = "TrainedModel", ModelId = 3, ModelName = TestData.Model.Name, Enemies = Enemies, Seed = -12, Threads = 8,
        RequestedThreads = 5, Recording = new RecordingSettingsDto { Outcome = "ExitReached", StepsFrom = 3, PathTo = 2.5m, Maximum = 9, WithProbabilities = true },
    };

    private TrainingDto training = TestData.CreateTraining(
        5,
        TrainingStates.Completed,
        TestData.CreateStage(1, TrainingStageStates.Reached, 1, 1),
        TestData.CreateStage(2, TrainingStageStates.Reached, 1, 1) with { WithEnemies = true, EnemyCount = 5, MaxTurns = 321 }) with
    {
        Sides = [new TrainingSideDto(ActorSides.Hero, 4, HasUsableModel: true, SeesEnemies: true)],
        BlockSharePercent = 17,
        ActorSpeed = 5,
        VisionRadius = 8,
        Enemies = Enemies with { Brain = "Random", ModelId = null, ModelName = null },
    };

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task UnchangedCopySendsTheSettingsAndTheSeed(bool isLiveRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, isLiveRun ? Routes.GetRunLike(16) : Routes.GetStartSeriesLike(16));
        page.WaitForAssertion(() => Assert.Contains("Filled from", page.Markup));
        Assert.Contains("equal maps", page.GetDescription(isLiveRun ? "Seed" : "Seed of all series").TextContent);
        Assert.IsEmpty(sent);

        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var enemies = new EnemySettingsDto
        {
            Way = "Per10x10BySide", Value = 2.5m, Distance = 7, Speed = 4, VisionRadius = 9, Brain = "TrainedModel", ModelId = 3,
        };
        IEpisodeSettingsDto expected = isLiveRun
            ? new StartLiveRunDto
            {
                Width = 31, Height = 21, BlockSharePercent = 13, MaxTurns = 432, ActorSpeed = 4, VisionRadius = 7,
                Brain = "TrainedModel", ModelId = 3, Enemies = enemies, Seed = -12,
            }
            : new StartSeriesDto
            {
                Episodes = 77, Width = 31, Height = 21, BlockSharePercent = 13, MaxTurns = 432, ActorSpeed = 4, VisionRadius = 7,
                Brain = "TrainedModel", ModelId = 3, Enemies = enemies, Seed = -12, Threads = 5, Recording = series.Recording,
            };
        Assert.AreEqual(expected, sent[0]);
    }

    /// <summary>A series from before the ways of setting the enemies, without recording and with automatic threads.</summary>
    [TestMethod]
    public async Task PlainSeriesIsCopiedAlsoWhenItHasTheDefaults()
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset with { Width = 44 }]);
        series = TestData.CreateSeries(16, SeriesStates.Running) with
        {
            Width = 10, Height = 10, MaxTurns = 100, Threads = 12, Recording = null,
        };
        var page = Render(context, isLiveRun: false, Routes.GetStartSeriesLike(16));

        page.WaitForAssertion(() => Assert.AreEqual("10", page.GetValue("Width")));
        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var copy = (StartSeriesDto)sent[0];
        Assert.AreEqual((10, 1000, null, null, null), (copy.Width, copy.Episodes, copy.Threads, copy.Recording, copy.Enemies));
    }

    [TestMethod]
    [DataRow(true, 2)]
    [DataRow(false, 2)]
    [DataRow(true, 1)]
    [DataRow(false, 1)]
    public async Task StageGivesItsConditionsAndTheModelOfTheTraining(bool isLiveRun, int stage)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, isLiveRun ? Routes.GetRun(5, stage) : Routes.GetStartSeries(5, stage));
        page.WaitForAssertion(() => Assert.Contains($"stage {stage}. {stage}0x{stage}0", page.Markup));
        Assert.IsNull(page.GetValue(isLiveRun ? "Seed" : "Seed of all series"));

        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var start = sent[0];
        Assert.AreEqual(
            (stage * 10, stage * 10, 17, stage == 1 ? 200 : 321, 5, 8, "TrainedModel", 5L),
            (start.Width, start.Height, start.BlockSharePercent, start.MaxTurns, start.ActorSpeed, start.VisionRadius, start.Brain,
                start.ModelId));
        Assert.AreEqual(
            stage == 1
                ? new EnemySettingsDto { Way = "Per10x10BySide", Value = 0 }
                : new EnemySettingsDto
                {
                    Way = "Per10x10BySide", Value = 2.5m, Distance = 7, Speed = 4, VisionRadius = 9, Brain = "Random",
                },
            start.Enemies);
        if (start is StartSeriesDto one)
        {
            Assert.AreEqual((100, null, null), (one.Episodes, one.Threads, one.Recording));
        }
    }

    /// <summary>The model of the enemies is missing: only a stage with enemies needs another brain.</summary>
    [TestMethod]
    [DataRow(true, 2)]
    [DataRow(false, 2)]
    [DataRow(true, 1)]
    public async Task MissingModelOfTheEnemiesIsMarkedWhenItIsNeeded(bool isDeleted, int stage)
    {
        await using var context = CreateContext();
        training = isDeleted
            ? training with { Enemies = Enemies with { ModelDeleted = true, ModelName = "Hunter" } }
            : training with
            {
                Learns = "BothAtOnce",
                Sides = [.. training.Sides, new TrainingSideDto(ActorSides.Enemy, 0, HasUsableModel: false, SeesEnemies: true)],
                Enemies = Enemies with { Brain = null, ModelId = null, ModelName = null },
            };
        var page = Render(context, isLiveRun: true, Routes.GetRun(5, stage));
        page.WaitForAssertion(() => Assert.Contains("Filled from", page.Markup));
        Assert.AreEqual(stage == 2, page.Markup.Contains("Choose another brain.", StringComparison.Ordinal));

        page.Click("Run");

        if (stage == 2)
        {
            Assert.IsEmpty(sent);
            Assert.AreEqual("", page.GetValue("Enemy brain") ?? "");
            Assert.StartsWith("Must be one of", page.GetDescription("Enemy brain").TextContent.Trim());
            UiTestContext.ChooseBrain(page, page, "Chaser", "Enemy brain");
            page.Click("Run");
        }

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(stage == 2 ? "Chaser" : null, sent[0].Enemies?.Brain);
    }

    /// <summary>Host has not marked it as deleted yet when it was read.</summary>
    [TestMethod]
    public async Task ModelThatIsNotInTheListIsMarkedWithoutATouch()
    {
        await using var context = CreateContext();
        var models = new TaskCompletionSource<IReadOnlyList<ModelDto>>();
        context.Api.Models = _ => models.Task;
        var page = Render(context, isLiveRun: true, Routes.GetRunLike(16));
        page.WaitForAssertion(() => Assert.AreEqual(TestData.Model.Name, page.GetValue("Brain")));
        Assert.IsTrue(page.GetButton("Run").IsDisabled());
        await page.SetAsync("Width", "35");

        await page.InvokeAsync(() => models.SetResult([]));

        page.WaitForAssertion(() =>
            Assert.StartsWith("This model cannot be chosen", page.GetDescription("Brain").TextContent.Trim()));
        Assert.AreEqual("35", page.GetValue("Width"));
        Assert.IsFalse(page.GetButton("Run").IsDisabled());
        page.Click("Run");
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    public async Task ValuesOutsideTheLimitsOfTodayAreShownWithTheirErrors()
    {
        await using var context = CreateContext();
        series = series with { MaxTurns = 10_001, RequestedThreads = 25, Recording = new RecordingSettingsDto { Maximum = 1_001 } };

        var page = Render(context, isLiveRun: false, Routes.GetStartSeriesLike(16));

        foreach (var (label, value) in new[] { ("Maximum turns", "10001"), ("Threads", "25"), ("Maximum recordings", "1001") })
        {
            page.WaitForAssertion(() => Assert.StartsWith("Must be", page.GetDescription(label).TextContent.Trim(), label));
            Assert.AreEqual(value, page.GetValue(label));
        }

        page.Click("Run");
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    [DataRow("/run?like=99", "Series 99 does not exist, or no longer.")]
    [DataRow("/run?like=", "The series of the address does not exist, or no longer.")]
    [DataRow("/run?like=abc", "Series abc does not exist, or no longer.")]
    [DataRow("/run?like=-1", "Series -1 does not exist, or no longer.")]
    [DataRow("/series/start?like=99999999999999999999", "Series 99999999999999999999 does not exist, or no longer.")]
    [DataRow("/series/start?training=99&stage=1", "Training 99 does not exist, or no longer.")]
    [DataRow("/series/start?stage=1", "The training of the address does not exist, or no longer.")]
    [DataRow("/run?training=5&stage=3", "has no stage 3.")]
    [DataRow("/run?training=5&stage=4294967297", "has no stage 4294967297.")]
    [DataRow("/run?training=5&stage=x", "has no stage x.")]
    [DataRow("/run?training=5", "has no stage.")]
    public async Task WithoutItsSourceTheFormSaysSoAndHasTheDefaults(string address, string expected)
    {
        await using var context = CreateContext();
        var isLiveRun = address.StartsWith(Routes.Run, StringComparison.Ordinal);

        var page = Render(context, isLiveRun, address);

        page.WaitForAssertion(() => Assert.Contains(expected, page.Markup));
        Assert.Contains("The form has its defaults.", page.Markup);
        Assert.AreEqual(("10", "Random"), (page.GetValue("Width"), page.GetValue("Brain")));
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    [TestMethod]
    public async Task SeriesOnAReadyMapIsNotCopied()
    {
        await using var context = CreateContext();
        series = series with { MapSource = new MapSourceDto(MapSourceDto.Json), BlockSharePercent = null };

        var page = Render(context, isLiveRun: false, Routes.GetStartSeriesLike(16));

        page.WaitForAssertion(() => Assert.Contains("A series on a ready map cannot be started here yet.", page.Markup));
        Assert.AreEqual("10", page.GetValue("Width"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SourceThatCannotBeReadIsReadAgainAndGivesNoDefaults(bool isLiveRun)
    {
        await using var context = CreateContext();
        var read = context.Api.Series;
        context.Api.Series = (_, _) => throw TestData.NotReady();
        var page = Render(context, isLiveRun, isLiveRun ? Routes.GetRunLike(16) : Routes.GetStartSeriesLike(16));
        page.WaitForAssertion(() => Assert.Contains("Series 16 cannot be read now", page.Markup));
        Assert.IsTrue(page.GetButton("Run").IsDisabled());
        Assert.IsEmpty(page.GetInputs("Width"));

        context.Api.Series = read;
        page.Click("Try again");

        page.WaitForAssertion(() => Assert.AreEqual("31", page.GetValue("Width")));
        Assert.IsFalse(page.GetButton("Run").IsDisabled());
    }

    /// <summary>In every order of the options, the presets and the source.</summary>
    [TestMethod]
    [DataRow("options presets source")]
    [DataRow("options source presets")]
    [DataRow("presets options source")]
    [DataRow("presets source options")]
    [DataRow("source options presets")]
    [DataRow("source presets options")]
    public async Task AnswersInEveryOrderGiveTheValuesOfTheSource(string order)
    {
        await using var context = CreateContext();
        var options = new TaskCompletionSource<OptionsDto>();
        var presets = new TaskCompletionSource<IReadOnlyList<PresetDto>>();
        var source = new TaskCompletionSource<SeriesDto>();
        context.Api.Options = _ => options.Task;
        context.Api.Presets = _ => presets.Task;
        context.Api.Series = (_, _) => source.Task;
        var page = Render(context, isLiveRun: false, Routes.GetStartSeriesLike(16));

        foreach (var answer in order.Split(' '))
        {
            Assert.IsTrue(page.GetButton("Run").IsDisabled() || answer == "presets");
            await page.InvokeAsync(() =>
            {
                switch (answer)
                {
                    case "options": options.SetResult(TestData.Options); break;
                    case "presets": presets.SetResult([TestData.DefaultPreset with { Width = 44 }]); break;
                    default: source.SetResult(series); break;
                }
            });
        }

        page.WaitForAssertion(() => Assert.AreEqual("31", page.GetValue("Width")));
        Assert.IsFalse(page.GetButton("Run").IsDisabled());
    }

    /// <summary>The page stays the same component when only its address changes.</summary>
    [TestMethod]
    public async Task AnotherSourceInTheAddressFillsTheFormAgain()
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun: true, Routes.GetRunLike(16));
        page.WaitForAssertion(() => Assert.AreEqual("31", page.GetValue("Width")));
        await page.SetAsync("Width", "35");
        var navigation = context.Services.GetRequiredService<NavigationManager>();

        await page.InvokeAsync(() => navigation.NavigateTo(Routes.Run));
        Assert.AreEqual("35", page.GetValue("Width"));
        await page.InvokeAsync(() => navigation.NavigateTo(Routes.GetRun(5, 2)));

        page.WaitForAssertion(() => Assert.AreEqual("20", page.GetValue("Width")));
        Assert.IsNull(page.GetValue("Seed"));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>(
            [TestData.Model, TestData.EnemyModel, TestData.Model with { Id = 5, Name = training.Name, VisionRadius = 8 }]);
        context.Api.Series = (id, _) => id == 16 ? Task.FromResult(series) : throw TestData.SeriesNotFound();
        context.Api.Training = (id, _) =>
            id == 5 ? Task.FromResult(training) : throw new ApiException(ErrorCodes.TrainingNotFound, 404);
        context.Api.StartSeries = (start, _, _) =>
        {
            sent.Add(start);
            return Task.FromResult(new SeriesStartedDto(17, 5));
        };
        context.Api.StartLiveRun = (start, _) =>
        {
            sent.Add(start);
            throw TestData.Refused("seed", "Enough for this test.");
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, bool isLiveRun, string address)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return isLiveRun ? context.RenderPage<RunPage>() : context.RenderPage<StartSeriesPage>();
    }
}
