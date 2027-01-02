using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, requirements 1 to 10: the variants on the page New training.</summary>
[TestClass]
public sealed class TrainingVariantsPageTests
{
    private const string Table = ".variant-table";
    private const string Exit = "Plus: reward for the exit";
    private const string Count = "Enemies: the value";

    private readonly List<(StartExperimentDto Experiment, string Key)> sent = [];

    /// <summary>AC-1, AC-9 and AC-10: nothing of the variants is there before the switch is on.</summary>
    [TestMethod]
    public async Task SwitchShowsTheVariantsAndHidesThemAgain()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        AssertOff();

        await SwitchAsync(page, true);
        Assert.IsTrue(page.HasButton("Start 2 trainings"));
        Assert.HasCount(1, page.GetInputs("Number of variants"));
        Assert.Contains("One start seed for all variants", page.Markup);
        Assert.Contains("A later stage can begin with another episode number", page.GetExplanation(page.GetInput("Seed")));
        Assert.Contains("The name of the experiment.", page.GetExplanation(page.GetInput("Name")));
        Assert.Contains("2 trainings, at least 30,000 episodes each, 60,000 in all", page.Find(".variants-size").TextContent);
        Assert.Contains("Add at least one setting that varies", page.Find(".variants").TextContent);
        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        await SwitchAsync(page, false);
        AssertOff();

        void AssertOff()
        {
            Assert.IsTrue(page.HasButton("Start"));
            Assert.IsEmpty(page.GetInputs("Number of variants"));
            Assert.IsFalse(page.HasButton("Add setting"));
            Assert.DoesNotContain("One start seed for all variants", page.Markup);
            Assert.DoesNotContain("A later stage can begin", page.GetExplanation(page.GetInput("Seed")));
            Assert.Contains("The name of the training", page.GetExplanation(page.GetInput("Name")));
        }
    }

    /// <summary>Requirement 7: the text stands at the seed, which has the same value with the switch on and off.</summary>
    [TestMethod]
    public async Task SeedHasItsTextBesideItAndKeepsItsValue()
    {
        const string Group = ".row-group";
        const string Text = ".one-seed";
        const string Smallest = "-9223372036854775808";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        Assert.IsNull(page.GetInput("Seed").Closest(Group));
        await page.SetAsync("Seed", Smallest);

        await SwitchAsync(page, true);
        var group = page.GetInput("Seed").Closest(Group);
        Assert.IsNotNull(group);
        Assert.AreEqual("One start seed for all variants", group.QuerySelector(Text)?.TextContent.Trim());
        Assert.HasCount(1, group.QuerySelectorAll("input"));
        Assert.AreEqual(Smallest, page.GetValue("Seed"));
        await page.SetAsync("Seed", "12");

        await SwitchAsync(page, false);
        Assert.IsNull(page.GetInput("Seed").Closest(Group));
        Assert.IsEmpty(page.FindAll(Text));
        Assert.AreEqual("12", page.GetValue("Seed"));

        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(12, sent[0].Experiment.Training!.Seed);
    }

    /// <summary>Requirement 1: a seed that is no number is still there, and refused, after the switch.</summary>
    [TestMethod]
    public async Task WrongSeedStaysAfterTheSwitch()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Seed", "abc");

        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);

        Assert.AreEqual("abc", page.GetValue("Seed"));
        Assert.IsEmpty(sent);
    }

    /// <summary>AC-2 and AC-11: from the table to the page of the experiment.</summary>
    [TestMethod]
    public async Task TableIsFilledAndSent()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Exit, "3");
        await SwitchAsync(page, true);
        await page.SetAsync("Number of variants", "4");
        await AddAsync(page, Exit);

        Assert.AreSequenceEqual(["3", "3", "3", "3"], Enumerable.Range(1, 4).Select(variant => page.GetValue(Cell(Exit, variant))));
        Assert.AreEqual(("varies", true), (page.GetValue(Exit), page.GetInput(Exit).IsDisabled()));
        Assert.AreSequenceEqual(
            ["Setting", "Variant 1", "Variant 2", "Variant 3", "Variant 4"],
            page.FindAll($"{Table} thead th").Select(head => head.TextContent.Trim()));
        Assert.Contains("the same value in every variant", page.Find(".variants-warning").TextContent);

        await page.SetAsync(Cell(Exit, 1), "1");
        await page.SetAsync(Cell(Exit, 2), "5");
        await page.SetAsync(Cell(Exit, 3), "10");
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".variants-warning")));
        await page.SetAsync("Number of variants", "3");
        page.WaitForAssertion(() => Assert.IsEmpty(page.GetInputs(Cell(Exit, 4))));
        page.Click("Start 3 trainings");

        page.WaitForAssertion(() => Assert.EndsWith("/experiments/7", GetNavigation(context).Uri));
        var (experiment, _) = sent.Single();
        Assert.AreSequenceEqual([1, 5, 10], experiment.Settings!.Single()!.Numbers!);
        Assert.IsNull(experiment.Training!.ExitReward);
        Assert.Contains("Experiment Exits is started with 3 trainings.", page.Markup);
    }

    /// <summary>
    /// AC-1 and AC-4: the common value of the enemies was emptied, or set to 0, between off and on. It does not count while the value
    /// varies, so the page has the same fields and sends the same as without this detour.
    /// </summary>
    [TestMethod]
    [DataRow("Hero", "")]
    [DataRow("Enemies", "")]
    [DataRow("Enemies", "0")]
    [DataRow("BothInTurns", "")]
    public async Task CommonValueOfTheEnemiesDoesNotCountWhileItVaries(string learns, string common)
    {
        var (expectedFields, expected) = await StartAsync(hasDetour: false);
        var (fields, experiment) = await StartAsync(hasDetour: true);

        Assert.AreSequenceEqual(expectedFields, fields);
        Assert.AreEqual(expected, experiment);
        Assert.AreEqual((7, 1), (sent[1].Experiment.Training!.Enemies!.Distance, sent[1].Experiment.Training!.Enemies!.Speed));

        async Task<(List<string?> Fields, string Experiment)> StartAsync(bool hasDetour)
        {
            await using var context = CreateContext();
            var page = context.RenderPage<StartTrainingPage>();
            await page.SetAsync(Count, "3");
            var mode = page.FindComponents<MudSelect<string>>()
                .Single(select => select.FindAll("input[aria-label='Who learns']").Count == 1);
            await page.InvokeAsync(() => mode.Instance.SelectOption(learns));
            await page.SetAsync("Min distance to hero at start", "7");
            await page.SetAsync("Enemy speed", "1");
            await SwitchAsync(page, true);
            await AddAsync(page, Count);
            await page.SetAsync(Cell(Count, 1), "1");
            await page.SetAsync(Cell(Count, 2), "2");
            await page.SetAsync("Enemies of stage 2", "4");
            if (hasDetour)
            {
                await SwitchAsync(page, false);
                await page.SetAsync(Count, common);
                await SwitchAsync(page, true);
            }

            var fields = page.FindAll("input[aria-label]").Select(input => input.GetAttribute("aria-label")).ToList();
            var starts = sent.Count;
            page.Click("Start 2 trainings");
            page.WaitForAssertion(() => Assert.HasCount(starts + 1, sent));
            return (fields, JsonSerializer.Serialize(sent[^1].Experiment));
        }
    }

    /// <summary>AC-2: the field has its value from before when the row goes.</summary>
    [TestMethod]
    public async Task RemovedRowGivesTheFieldBack()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Exit, "3");
        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        await page.SetAsync(Cell(Exit, 1), "8");

        page.Click($"Remove {Exit}");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(Table)));
        Assert.AreEqual(("3", false), (page.GetValue(Exit), page.GetInput(Exit).IsDisabled()));
    }

    /// <summary>A wrong common value does not count while it varies, and the errors stand in words at their cells.</summary>
    [TestMethod]
    [DataRow("Hero speed", "11", "Must be 1 to 10.")]
    [DataRow(Exit, "1.001", "Must have at most 2 decimals.")]
    public async Task ErrorStandsAtItsCellAndHindersTheStart(string label, string wrong, string error)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(label, wrong);
        await SwitchAsync(page, true);
        await AddAsync(page, label);
        await page.SetAsync(Cell(label, 1), "1");
        page.WaitForAssertion(() => Assert.StartsWith(error, GetNote(page, Cell(label, 2))));
        Assert.AreEqual("true", page.GetInput(Cell(label, 2)).GetAttribute("aria-invalid"));
        Assert.AreNotEqual("true", page.GetInput(Cell(label, 1)).GetAttribute("aria-invalid"));
        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        await page.SetAsync(Cell(label, 2), "2");
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    /// <summary>AC-2.</summary>
    [TestMethod]
    [DataRow("1")]
    [DataRow("11")]
    public async Task WrongNumberOfVariantsHindersTheStart(string number)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await SwitchAsync(page, true);
        await AddAsync(page, Exit);

        await page.SetAsync("Number of variants", number);

        page.WaitForAssertion(() => Assert.AreEqual("Must be 2 to 10.", page.GetDescription("Number of variants").TextContent.Trim()));
        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);
    }

    /// <summary>AC-6 and AC-7: ranges in the table of the stages, and its errors with the variants.</summary>
    [TestMethod]
    public async Task StagesShowTheValuesOfAllVariants()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        await page.SetAsync(Count, "3");
        await SwitchAsync(page, true);
        await AddAsync(page, Count);
        await page.SetAsync(Cell(Count, 2), "9");

        page.WaitForAssertion(() => Assert.AreEqual("3 to 9", page.GetInput("Enemies of stage 2").GetAttribute("placeholder")));
        Assert.IsTrue(string.IsNullOrEmpty(page.GetValue("Enemies of stage 2")));
        await page.SetAsync("Enemies of stage 2", "4");
        page.WaitForAssertion(() => Assert.Contains("No effect in stage 2", page.Find(".variant-effect").TextContent));
        Assert.AreEqual("4", page.GetValue("Enemies of stage 2"));
        page.Click("Calculate the enemies of stage 2 again");
        page.WaitForAssertion(() => Assert.AreEqual("3 to 9", page.GetInput("Enemies of stage 2").GetAttribute("placeholder")));

        await page.SetAsync("Turns of stage 1", "5000");
        await page.SetAsync(Cell(Count, 2), "10");
        page.WaitForAssertion(() => Assert.StartsWith(
            "Variant 2: At most 4,347: ", page.GetDescription("Turns of stage 1").TextContent.Trim()));

        await AddAsync(page, "Hero speed");
        await page.SetAsync(Cell("Hero speed", 1), "1");
        page.WaitForAssertion(() => Assert.Contains("5,000 to 15,000", page.Find(".new-stages tbody tr").TextContent));
    }

    /// <summary>AC-7: variant 1 alone could be started, variant 2 breaks one rule of a stage, and nothing is sent until it is right.</summary>
    /// <param name="common">Values of ordinary fields, set before the switch goes on.</param>
    /// <param name="varying">The setting that varies.</param>
    /// <param name="first">Of variant 1.</param>
    /// <param name="second">Of variant 2, not possible with the stages.</param>
    /// <param name="field">Where the error stands.</param>
    /// <param name="error">Its beginning. One at a cell needs no name of the variant.</param>
    [TestMethod]
    [DataRow("Turns of stage 1=10000", "Hero speed", "1", "3", "Turns of stage 1", "Variant 2: Turns x speed must be at most 20,000")]
    [DataRow("Enemies: the value=3;Turns of stage 1=5000", Count, "3", "10", "Turns of stage 1", "Variant 2: At most 4,347: ")]
    [DataRow("Enemies: the value=1;Min distance to hero at start=9;Enemies of stage 1=9", "Block share, %", "0", "20",
        "Enemies of stage 1", "Variant 2: At most 8 are possible")]
    [DataRow("Enemies: the value=1", "Min distance to hero at start", "9", "10",
        "Min distance to hero at start, variant 2", "Is 10, but must be smaller than the width of every stage with enemies, and stage 1 has 10")]
    public async Task StageThatIsWrongForOneVariantHindersTheStart(
        string common, string varying, string first, string second, string field, string error)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        foreach (var item in common.Split(';').Select(item => item.Split('=')))
        {
            await page.SetAsync(item[0], item[1]);
        }

        await SwitchAsync(page, true);
        await AddAsync(page, varying);
        await page.SetAsync(Cell(varying, 1), first);
        await page.SetAsync(Cell(varying, 2), second);

        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.StartsWith(error, page.GetDescription(field).TextContent.Trim()));
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        await page.SetAsync(Cell(varying, 2), first);
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    /// <summary>AC-7: 9 enemies are too many for 20% blocks in stage 1, but 8 are typed there.</summary>
    [TestMethod]
    public async Task TypedNumberTakesThePlaceOfOneThatIsTooHigh()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        await page.SetAsync(Count, "9");
        await page.SetAsync("Min distance to hero at start", "9");
        await SwitchAsync(page, true);
        await AddAsync(page, "Block share, %");
        await page.SetAsync(Cell("Block share, %", 1), "0");
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.StartsWith(
            "Variant 2: Gives 9 enemies in stage 1 with 10x10, but at most 8", page.GetDescription(Count).TextContent.Trim()));
        Assert.IsEmpty(sent);

        await page.SetAsync("Enemies of stage 1", "8");
        page.Click("Start 2 trainings");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(8, sent[0].Experiment.Training!.Stages![0]!.EnemyCount);
    }

    /// <summary>AC-6: with typed numbers in all stages with enemies the variants would be equal.</summary>
    [TestMethod]
    public async Task ValueOfTheEnemiesWithoutEffectHindersTheStart()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        await page.SetAsync(Count, "3");
        await SwitchAsync(page, true);
        await AddAsync(page, Count);
        await page.SetAsync(Cell(Count, 2), "5");
        foreach (var stage in new[] { 1, 2, 3 })
        {
            await page.SetAsync($"Enemies of stage {stage}", "4");
        }

        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        page.Click("Calculate the enemies of stage 2 again");
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual([4, null, 4], sent[0].Experiment.Training!.Stages!.Select(stage => stage!.EnemyCount));
    }

    /// <summary>AC-5.</summary>
    [TestMethod]
    public async Task CellOfAModelShowsItsRadiusAndIsLocked()
    {
        const string Brain = "Enemy brain";
        const string Radius = "Enemy vision radius";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        await page.SetAsync(Radius, "7");
        await SwitchAsync(page, true);
        await AddAsync(page, Brain);
        await AddAsync(page, Radius);
        UiTestContext.ChooseBrain(page, page, TestData.EnemyModel.Name, Cell(Brain, 2));

        page.WaitForAssertion(() => Assert.AreEqual(
            ("9", true), (page.GetValue(Cell(Radius, 2)), page.GetInput(Cell(Radius, 2)).IsDisabled())));
        Assert.AreEqual(("7", false), (page.GetValue(Cell(Radius, 1)), page.GetInput(Cell(Radius, 1)).IsDisabled()));
        Assert.Contains("Vision radius 9", page.Find(Table).TextContent);

        UiTestContext.ChooseBrain(page, page, "Random", Cell(Brain, 2));
        page.WaitForAssertion(() => Assert.AreEqual(
            ("7", false), (page.GetValue(Cell(Radius, 2)), page.GetInput(Cell(Radius, 2)).IsDisabled())));

        UiTestContext.ChooseBrain(page, page, TestData.EnemyModel.Name, Cell(Brain, 1));
        UiTestContext.ChooseBrain(page, page, TestData.EnemyModel.Name, Cell(Brain, 2));
        page.WaitForAssertion(() => Assert.Contains(Radius, page.Find(".variants-removed").TextContent));
        Assert.AreEqual(("varies", true), (page.GetValue(Radius), page.GetInput(Radius).IsDisabled()));
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    /// <summary>AC-7: what Host refuses stands at its cell, and what has no field is shown above.</summary>
    [TestMethod]
    public async Task RefusalsAreShown()
    {
        await using var context = CreateContext();
        context.Api.StartExperiment = (_, _, _) => throw new ApiException(
            ErrorCodes.ValidationFailed,
            400,
            fieldErrors: new Dictionary<string, IReadOnlyList<string>>
            {
                ["settings[0].numbers[1]"] = ["Not this one."], ["training.seed"] = ["Strange."],
            });
        var page = context.RenderPage<StartTrainingPage>();
        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        page.Click("Start 2 trainings");

        page.WaitForAssertion(() => Assert.AreEqual("Not this one.", GetNote(page, Cell(Exit, 2))));
        Assert.AreEqual("seed: Strange.", page.Find(".unplaced-error").TextContent);
        await page.SetAsync(Cell(Exit, 2), "2");
        page.WaitForAssertion(() => Assert.DoesNotContain("Not this one.", page.Markup));
    }

    /// <summary>AC-12: a lost answer, then 503, then success; and a double click.</summary>
    [TestMethod]
    public async Task UnknownResultLocksTheFormUntilTheSameStartSucceeds()
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource<ExperimentStartedDto>();
        context.Api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            return sent.Count switch
            {
                1 => throw TestData.Lost(),
                < 5 => throw new ApiException(ErrorCodes.DatabaseNotReady, 503),
                _ => answer.Task,
            };
        };
        var page = context.RenderPage<StartTrainingPage>();
        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        var start = page.GetButton("Start 2 trainings");
        start.Click();
        for (var tries = 1; tries < 4; tries++)
        {
            var made = tries;
            Assert.IsTrue(SpinWait.SpinUntil(() => sent.Count >= made, TimeSpan.FromSeconds(30)));
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(4)));
        }

        page.WaitForAssertion(() => Assert.IsTrue(page.HasButton("Try again")));
        Assert.Contains("Could not confirm whether the experiment was created", page.Markup);
        foreach (var label in new[] { "Number of variants", Cell(Exit, 1), Cell(Exit, 2), "Seed", "Name", "Turns of stage 1" })
        {
            Assert.IsTrue(page.GetInput(label).IsDisabled(), label);
        }

        Assert.IsTrue(GetSwitch(page).IsDisabled());
        foreach (var button in new[] { "Start 2 trainings", $"Remove {Exit}", "Add setting" })
        {
            Assert.IsTrue(page.GetButton(button).IsDisabled(), button);
        }

        page.Click("Try again");
        page.WaitForAssertion(() => Assert.HasCount(5, sent));
        answer.SetResult(new ExperimentStartedDto(7, "Exits", 5));
        page.WaitForAssertion(() => Assert.EndsWith("/experiments/7", GetNavigation(context).Uri));
        Assert.HasCount(1, sent.Select(item => item.Key).Distinct().ToList());
        Assert.HasCount(1, sent.Select(item => item.Experiment).Distinct().ToList());
    }

    /// <summary>AC-12.</summary>
    [TestMethod]
    public async Task DoubleClickSendsOneStart()
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource<ExperimentStartedDto>();
        context.Api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            return answer.Task;
        };
        var page = context.RenderPage<StartTrainingPage>();
        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        var button = page.FindComponents<BusyButton>().Single(item => item.Instance.Text == "Start 2 trainings").Instance;

        // Both before the page is drawn again.
        var clicks = page.InvokeAsync(() => Task.WhenAll(button.OnClick.InvokeAsync(), button.OnClick.InvokeAsync()));
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        answer.SetResult(new ExperimentStartedDto(7, "Exits", 5));
        await clicks;

        Assert.HasCount(1, sent);
        Assert.HasCount(1, GetNavigation(context).History.ToList());
    }

    /// <summary>Every cell has its name, its limits and its explanation for screen readers and for the tooltip.</summary>
    [TestMethod]
    public async Task EveryCellIsNamedAndExplained()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        await SwitchAsync(page, true);
        foreach (var setting in TestData.Options.Training.Modes[0].WithEnemies!.VaryingSettings)
        {
            await AddAsync(page, GetLabel(setting));
        }

        // The explanation, then the limits, which a brain does not have. A cell shows neither.
        var texts = page.FindAll("span[hidden], div[hidden], [id][hidden]").DistinctBy(item => item.Id)
            .ToDictionary(item => item.Id!, item => item.TextContent.Trim());
        var inputs = page.FindAll($"{Table} input").ToLookup(input => input.GetAttribute("aria-label"));
        foreach (var setting in TestData.Options.Training.Modes[0].WithEnemies!.VaryingSettings)
        {
            foreach (var variant in new[] { 1, 2 })
            {
                var cell = Cell(GetLabel(setting), variant);
                var described = inputs[cell].Single().GetAttribute("aria-describedby")!.Split(' ')
                    .Where(texts.ContainsKey).Select(id => texts[id]).ToList();
                Assert.HasCount(setting == VaryingSettings.EnemyBrain ? 1 : 2, described, cell);
                Assert.DoesNotContain("", described, cell);
            }
        }

        Assert.HasCount(13, page.FindAll($"{Table} tbody tr"));
        Assert.IsTrue(page.GetButton("Add setting").IsDisabled());
        page.Click("Start 2 trainings");
        page.WaitForAssertion(() => Assert.HasCount(13, sent.Single().Experiment.Settings!));
    }

    private static string GetLabel(string setting) => setting == VaryingSettings.ThresholdPercent
        ? "Threshold, % of found exits"
        : SettingTexts.GetVaryingLabel(setting);

    private static string Cell(string label, int variant) => $"{label}, variant {variant}";

    /// <summary>The visible text under a cell.</summary>
    private static string GetNote(IRenderedComponent<MainLayout> page, string label) =>
        page.GetInput(label).Closest("td")!.QuerySelector(".mud-input-helper-text")?.TextContent.Trim() ?? "";

    private static IElement GetSwitch(IRenderedComponent<MainLayout> page) => page.Find(".variants input[type=checkbox]");

    private static async Task SwitchAsync(IRenderedComponent<MainLayout> page, bool isOn)
    {
        await GetSwitch(page).ChangeAsync(isOn);
        page.WaitForAssertion(() => Assert.AreEqual(isOn, page.GetInputs("Number of variants").Count == 1));
    }

    private static async Task AddAsync(IRenderedComponent<MainLayout> page, string label)
    {
        await page.GetButton("Add setting").ClickAsync();
        page.WaitForElements(".mud-popover-open .mud-menu-item").Single(item => item.TextContent.Trim() == label).Click();
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs(Cell(label, 2))));
    }

    private static BunitNavigationManager GetNavigation(UiTestContext context) =>
        (BunitNavigationManager)context.Services.GetRequiredService<NavigationManager>();

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, TestData.EnemyModel]);
        context.Api.ProposedStages = (query, _) => Task.FromResult<IReadOnlyList<ProposedStageDto>>(
            [.. TestData.ProposedStages.Select(stage => stage with { WithEnemies = (query.EnemyValue ?? query.EnemyCount) > 0 })]);
        context.Api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            return Task.FromResult(new ExperimentStartedDto(7, "Exits", 5));
        };
        return context;
    }
}
