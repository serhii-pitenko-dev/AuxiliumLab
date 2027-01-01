using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>The form of a training with enemies (spec 0014, AC-21 and AC-26).</summary>
[TestClass]
public sealed class TrainingWithEnemiesPageTests
{
    private const string Stages = ".new-stages";
    private const string Count = "Enemies: the value";
    private const string Distance = "Min distance to hero at start";
    private const string Speed = "Enemy speed";
    private const string Radius = "Enemy vision radius";
    private const string PerStage = "Episodes per stage";
    private const string PerPhase = "Learnings per phase";

    /// <summary>What Host proposes for the hero with enemies: the first stage has none.</summary>
    private static readonly IReadOnlyList<ProposedStageDto> ForHero =
        [new(10, 10, 3_000, 200, false, 0), new(10, 10, 10_000, 200, true, 1), new(30, 30, 10_000, 600, true, 1)];

    private static readonly IReadOnlyList<ProposedStageDto> ForEnemies =
        [new(10, 10, 30_000, 200, true, 1), new(30, 30, 30_000, 600, true, 1)];

    private static readonly string[] HeroRewards =
    [
        "Plus: reward for the exit", "Minus: hero is caught", "Minus: no exit, for all steps of the longest episode together",
        "Minus: for each hit into a wall",
    ];

    private static readonly string[] EnemyRewards =
    [
        "Plus: catch, for every enemy", "Plus: bonus of the one that catches", "Minus: hero reaches the exit",
        "Minus: no catch, for all steps of the longest episode together", "Minus: enemy, for each hit into a wall",
    ];

    private readonly List<StartTrainingDto> sent = [];

    [TestMethod]
    public async Task WithoutEnemiesNothingOfThemIsShownOrSent()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();

        AssertShown(page, HeroRewards[0], HeroRewards[2], "Threshold, % of found exits");
        AssertHidden(page, [Distance, Speed, Radius, "Enemy brain", "Brain of the hero", HeroRewards[1], .. EnemyRewards]);
        Assert.IsEmpty(page.FindAll("[aria-label='Stage 1 with enemies']"));
        Assert.Contains("the last rollout is played to its end", page.Markup);

        var training = Start(page);
        Assert.AreEqual(("Hero", 55), (training.Learns, training.ThresholdPercent));
        Assert.AreEqual(new EnemySettingsDto { Way = "Per10x10BySide", Value = 0 }, training.Enemies);
        Assert.IsNull(training.CaughtPenalty);
        Assert.IsNull(training.EnemyRewards);
        Assert.IsTrue(training.Stages!.All(stage => stage!.WithEnemies is null));
    }

    [TestMethod]
    public async Task EveryValueOfAHeroAgainstEnemiesIsSentAsItStandsInTheForm()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(Count, "3");
        page.WaitForAssertion(() => Assert.AreEqual("3000", page.GetValue("Episodes of stage 1")));
        AssertShown(page, [Distance, Speed, Radius, "Enemy brain", .. HeroRewards]);
        AssertHidden(page, ["Brain of the hero", .. EnemyRewards]);

        Assert.Contains(TestData.EnemyModel.Name, UiTestContext.ChooseBrain(page, page, TestData.EnemyModel.Name, "Enemy brain"));
        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput(Radius).IsDisabled()));
        await SetAsync(
            page,
            ("Block share, %", "11"), ("Hero speed", "4"), ("Vision radius", "6"), (Distance, "7"), (Speed, "5"),
            (HeroRewards[0], "2.25"), (HeroRewards[1], "-3.5"), (HeroRewards[2], "-0.75"), (HeroRewards[3], "-0.0005"), ("Threshold, % of found exits", "41"),
            ("Seed", "8"), ("Turns of stage 2", "51"));

        var training = Start(page);
        Assert.AreEqual(
            new StartTrainingDto
            {
                Learns = "Hero",
                BlockSharePercent = 11,
                ActorSpeed = 4,
                VisionRadius = 6,
                Enemies = new EnemySettingsDto
                {
                    Count = 3, Distance = 7, Speed = 5, VisionRadius = 9, Brain = "TrainedModel", ModelId = 3,
                },
                ExitReward = 2.25m,
                CaughtPenalty = -3.5m,
                Penalty = -0.75m,
                WallPenalty = -0.0005m,
                ThresholdPercent = 41,
                Seed = 8,
            },
            training with { Stages = null });
        Assert.AreSequenceEqual(
            [
                Stage(10, 10, 3_000, 200, false), Stage(10, 10, 10_000, 51, true), Stage(30, 30, 10_000, 600, true),
            ],
            training.Stages!);
    }

    [TestMethod]
    public async Task EveryValueOfLearningEnemiesIsSentAsItStandsInTheForm()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await ChooseModeAsync(page, "Enemies");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        Assert.AreEqual(("1", "30000"), (page.GetValue(Count), page.GetValue(PerStage)));
        AssertShown(page, ["Brain of the hero", Distance, Speed, Radius, "Threshold, % of catches", .. EnemyRewards]);
        AssertHidden(page, ["Enemy brain", .. HeroRewards]);
        Assert.IsEmpty(page.FindAll("[aria-label='Stage 1 with enemies']"));

        Assert.AreSequenceEqual(
            [UiTestContext.RandomInList, UiTestContext.GoRightInList, TestData.Model.Name],
            UiTestContext.ChooseBrain(page, page, TestData.Model.Name, "Brain of the hero"));
        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Vision radius").IsDisabled()));
        await SetAsync(
            page,
            (Count, "4"), (Distance, "6"), (Speed, "3"), (Radius, "8"), (EnemyRewards[0], "1.5"), (EnemyRewards[1], "0.35"),
            (EnemyRewards[2], "-2.5"), (EnemyRewards[3], "-0.45"), (EnemyRewards[4], "-0.005"), ("Threshold, % of catches", "42"));
        Assert.AreEqual("1.28", page.Find(".halfway-catch-reward").TextContent);
        Assert.AreEqual("PPO enemies 30x30 b20 r8 s3 e4", page.GetValue("Name"));

        var training = Start(page);
        Assert.AreEqual(
            new StartTrainingDto
            {
                Learns = "Enemies",
                BlockSharePercent = 20,
                ActorSpeed = 3,
                VisionRadius = 7,
                Brain = "TrainedModel",
                ModelId = 3,
                Enemies = new EnemySettingsDto { Count = 4, Distance = 6, Speed = 3, VisionRadius = 8 },
                EnemyRewards = new EnemyRewardsDto { CatchReward = 1.5m, CatchBonus = 0.35m, ExitPenalty = -2.5m, Penalty = -0.45m, WallPenalty = -0.005m },
                ThresholdPercent = 42,
            },
            training with { Stages = null });
        Assert.AreSequenceEqual(
            [Stage(10, 10, 30_000, 200, true), Stage(30, 30, 30_000, 600, true)], training.Stages!);
    }

    /// <summary>
    /// Both sides have all their fields, and there is neither an opponent nor a threshold. Only when they take turns there is
    /// anything about it, also after the user has given a number for it.
    /// </summary>
    [TestMethod]
    [DataRow("BothInTurns", 7)]
    [DataRow("BothAtOnce", null)]
    public async Task EveryValueOfBothSidesIsSentAsItStandsInTheForm(string mode, int? learningsPerPhase)
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        AssertHidden(page, PerPhase);
        await ChooseModeAsync(page, "BothInTurns");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        Assert.AreEqual(("1", "3"), (page.GetValue(Count), page.GetValue(PerPhase)));
        Assert.Contains("that of the enemies, in turns.", page.Markup);
        await page.SetAsync(PerPhase, "7");
        await ChooseModeAsync(page, mode);
        if (learningsPerPhase is null)
        {
            page.WaitForAssertion(() => AssertHidden(page, PerPhase));
            Assert.Contains("that of the enemies, both at the same time, in the same games.", page.Markup);
            Assert.DoesNotContain("that of the enemies, in turns", page.Markup);
            Assert.DoesNotContain("phase", page.Markup);
        }
        else
        {
            AssertShown(page, PerPhase);
        }

        AssertShown(page, [Distance, Speed, Radius, .. HeroRewards, .. EnemyRewards]);
        AssertHidden(page, "Brain of the hero", "Enemy brain", "Threshold, % of found exits", "Threshold, % of catches");
        Assert.IsEmpty(page.FindAll("[aria-label='Stage 1 with enemies']"));
        Assert.DoesNotContain("The training ends early", page.Markup);

        await SetAsync(
            page,
            ("Hero speed", "4"), ("Vision radius", "6"), (Count, "4"), (Distance, "6"),
            (Speed, "2"), (Radius, "8"), (HeroRewards[0], "2.25"), (HeroRewards[1], "-3.5"), (HeroRewards[2], "-0.8"), (HeroRewards[3], "-0.0001"),
            (EnemyRewards[0], "1.5"), (EnemyRewards[1], "0.35"), (EnemyRewards[2], "-2.5"), (EnemyRewards[3], "-0.4"),
            (EnemyRewards[4], "-0.005"));
        Assert.AreEqual("PPO both 30x30 b20 r6 s4 e4", page.GetValue("Name"));
        Assert.Contains("800 / 400", page.GetRows(Stages)[0]);
        Assert.Contains("-0.001 / -0.001", page.GetRows(Stages)[0]);

        var training = Start(page);
        Assert.AreEqual(
            new StartTrainingDto
            {
                Learns = mode,
                LearningsPerPhase = learningsPerPhase,
                BlockSharePercent = 20,
                ActorSpeed = 4,
                VisionRadius = 6,
                Enemies = new EnemySettingsDto { Count = 4, Distance = 6, Speed = 2, VisionRadius = 8 },
                ExitReward = 2.25m,
                CaughtPenalty = -3.5m,
                Penalty = -0.8m,
                WallPenalty = -0.0001m,
                EnemyRewards = new EnemyRewardsDto { CatchReward = 1.5m, CatchBonus = 0.35m, ExitPenalty = -2.5m, Penalty = -0.4m, WallPenalty = -0.005m },
            },
            training with { Stages = null });
        Assert.IsTrue(training.Stages!.All(stage => stage!.WithEnemies is true));
    }

    /// <summary>The mode has no threshold, so the default one of the next mode comes back, or that of the user.</summary>
    [TestMethod]
    [DataRow("BothInTurns", null, "30")]
    [DataRow("BothInTurns", "55", "55")]
    [DataRow("BothAtOnce", null, "30")]
    [DataRow("BothAtOnce", "55", "55")]
    public async Task ThresholdComesBackAfterAModeWithoutOne(string mode, string? typed, string expected)
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        if (typed is not null)
        {
            // The number that stands there already is no change for the browser, so it only reports the typing.
            await page.GetInput("Threshold, % of found exits").InputAsync(typed);
        }

        await ChooseModeAsync(page, mode);
        await ChooseModeAsync(page, "Enemies");

        page.WaitForAssertion(() => Assert.AreEqual(expected, page.GetValue("Threshold, % of catches")));
    }

    /// <summary>The faster side decides.</summary>
    [TestMethod]
    [DataRow("4", "2")]
    [DataRow("2", "4")]
    public async Task LongestEpisodeOfBothSidesIsLimited(string speedOfHero, string speedOfEnemies)
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await ChooseModeAsync(page, "BothInTurns");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        await SetAsync(page, ("Hero speed", speedOfHero), (Speed, speedOfEnemies), ("Turns of stage 1", "5001"));

        page.WaitForAssertion(() => Assert.Contains("Turns x speed must be at most 20,000.", page.Markup));
    }

    /// <summary>Who learns, the number, the speeds and the distance: each is asked for as it stands in the form.</summary>
    [TestMethod]
    public async Task UnchangedStagesFollowTheSettings()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        AssertLast("propose 30x30 3");
        await page.SetAsync("Hero speed", "4");
        await page.SetAsync("Vision radius", "6");
        Assert.HasCount(1, GetProposals(context));

        await page.SetAsync(Count, "2");
        AssertLast("propose 30x30 4 Hero, 2 enemies, speed 2, distance 5");
        await page.SetAsync(Speed, "3");
        AssertLast("propose 30x30 4 Hero, 2 enemies, speed 3, distance 5");
        await page.SetAsync(Distance, "8");
        AssertLast("propose 30x30 4 Hero, 2 enemies, speed 3, distance 8");
        await page.SetAsync("Hero speed", "2");
        AssertLast("propose 30x30 2 Hero, 2 enemies, speed 3, distance 8");
        await ChooseModeAsync(page, "Enemies");
        AssertLast("propose 30x30 2 Enemies, 2 enemies, speed 3, distance 8");
        var asked = GetProposals(context).Length;
        await SetAsync(page, (Radius, "7"), (EnemyRewards[0], "2"), (Distance, "0"));
        Assert.HasCount(asked, GetProposals(context));

        void AssertLast(string call) => page.WaitForAssertion(() => Assert.AreEqual(call, GetProposals(context)[^1]));
    }

    [TestMethod]
    public async Task ChangedStagesStayUntilTheUserAsksForOthers()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync("Turns of stage 2", "77");

        await page.SetAsync(Count, "2");

        Assert.AreEqual("77", page.GetValue("Turns of stage 2"));
        Assert.HasCount(1, GetProposals(context));
        Assert.HasCount(3, page.FindAll("[aria-label$=' with enemies'][checked]"));
        page.Click("Propose stages");
        page.WaitForAssertion(() => Assert.AreEqual("200", page.GetValue("Turns of stage 2")));
    }

    [TestMethod]
    public async Task EpisodesOfTheUserStayWithAnotherProposal()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(PerStage, "500");
        await page.GetInput(PerStage).BlurAsync(new FocusEventArgs());

        await ChooseModeAsync(page, "Enemies");

        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        Assert.AreEqual(
            ("500", "500", "500"),
            (page.GetValue(PerStage), page.GetValue("Episodes of stage 1"), page.GetValue("Episodes of stage 2")));
    }

    [TestMethod]
    public async Task FirstStageWithoutEnemiesCanBeRemovedAndMarksCanBeChanged()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(Count, "1");
        page.WaitForAssertion(() => Assert.AreEqual("3000", page.GetValue("Episodes of stage 1")));
        Assert.HasCount(2, page.FindAll("[aria-label$=' with enemies'][checked]"));

        page.Click("Remove stage 1");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        await page.Find("[aria-label='Stage 1 with enemies']").ChangeAsync(false);

        Assert.AreSequenceEqual([false, true], Start(page).Stages!.Select(stage => stage!.WithEnemies));
    }

    [TestMethod]
    public async Task TrainingNeedsAStageWithEnemies()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(Count, "1");
        page.WaitForAssertion(() => Assert.AreEqual("3000", page.GetValue("Episodes of stage 1")));
        await page.Find("[aria-label='Stage 2 with enemies']").ChangeAsync(false);
        await page.Find("[aria-label='Stage 3 with enemies']").ChangeAsync(false);

        page.WaitForAssertion(() => Assert.Contains("At least one stage must have enemies.", page.Markup));
        page.Click("Start");
        await context.AdvanceAsync(page, 2);

        Assert.IsEmpty(sent);
    }

    /// <summary>The default threshold belongs to the number of enemies, but not the one of the user.</summary>
    [TestMethod]
    [DataRow(null, "30", "55")]
    [DataRow("55", "55", "55")]
    public async Task DefaultThresholdFollowsTheSettings(string? typed, string withEnemies, string without)
    {
        const string threshold = "Threshold, % of found exits";
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        if (typed is not null)
        {
            // The number that stands there already is no change for the browser, so it only reports the typing.
            await page.GetInput(threshold).InputAsync(typed);
        }

        await page.SetAsync(Count, "1");
        page.WaitForAssertion(() => Assert.AreEqual(withEnemies, page.GetValue(threshold)));
        await page.SetAsync(Count, "0");
        page.WaitForAssertion(() => Assert.AreEqual(without, page.GetValue(threshold)));
    }

    [TestMethod]
    public async Task RowsAreCheckedAgainstTheEnemies()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(Count, "20");
        page.WaitForAssertion(() => Assert.AreEqual("3000", page.GetValue("Episodes of stage 1")));

        await page.SetAsync("Turns of stage 1", "2500");
        await page.SetAsync("Turns of stage 2", "2500");
        page.WaitForAssertion(() => Assert.Contains("At most 2,325: all actors together", page.GetRows(Stages)[1][4]));
        Assert.DoesNotContain("At most", page.GetRows(Stages)[0][4]);

        // The distance is the first error and the only one: nobody knows how many enemies there will be.
        await page.SetAsync(Distance, "10");
        page.WaitForAssertion(() => Assert.DoesNotContain("At most", page.GetRows(Stages)[1][4]));
        Assert.StartsWith(
            "Is 10, but must be smaller than the width of every stage with enemies, and stage 2 has 10: set a smaller distance, a wider "
            + "stage, or a stage without enemies.",
            page.GetDescription(Distance).TextContent.Trim());
        page.Click("Start");
        await context.AdvanceAsync(page, 2);
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    public async Task ReasonOfARefusedProposalIsShown()
    {
        await using var context = CreateContext();
        var page = await RenderWithFixedNumberAsync(context);
        context.Api.ProposedStages = (_, _) => throw TestData.Refused("enemyDistance", "Must be smaller than the width.");

        await page.SetAsync(Count, "1");

        page.WaitForAssertion(() => Assert.Contains("Must be smaller than the width.", page.Markup));
        Assert.HasCount(3, page.GetRows(Stages));
    }

    [TestMethod]
    [DataRow("learns", "Who learns")]
    [DataRow("enemies.count", Count)]
    [DataRow("enemies.distance", Distance)]
    [DataRow("enemies.speed", Speed)]
    [DataRow("enemies.visionRadius", Radius)]
    [DataRow("enemies.brain", "Enemy brain")]
    [DataRow("caughtPenalty", "Minus: hero is caught")]
    public async Task ErrorOfTheServerStandsAtItsField(string field, string label)
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused(field, "Not this.");
        var page = await RenderWithFixedNumberAsync(context);
        await page.SetAsync(Count, "1");
        page.WaitForAssertion(() => Assert.AreEqual("3000", page.GetValue("Episodes of stage 1")));

        page.Click("Start");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(label).TextContent.Trim()));
    }

    [TestMethod]
    public async Task ErrorOfTheServerStandsAtTheLearningsPerPhase()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused("learningsPerPhase", "Not this.");
        var page = await RenderWithFixedNumberAsync(context);
        await ChooseModeAsync(page, "BothInTurns");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));

        page.Click("Start");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(PerPhase).TextContent.Trim()));
    }

    /// <summary>Spec 0021, AC-32: the numbers of the stages follow the way, the value, the size and the mark.</summary>
    [TestMethod]
    public async Task NumberOfEveryStageFollowsTheSettings()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        AssertNumbers("0", "0", "0");
        await page.SetAsync(Count, "3");
        AssertNumbers("0", "3", "9");
        await page.ChooseWayAsync(EnemyWay.Per10x10ByArea);
        AssertNumbers("0", "3", "27");
        await page.SetAsync("Width of stage 2", "20");
        AssertNumbers("0", "6", "27");
        await page.Find("[aria-label='Stage 1 with enemies']").ChangeAsync(true);
        AssertNumbers("3", "6", "27");

        await page.SetAsync(Count, "1.5");
        AssertNumbers("2", "3", "14");
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        page.WaitForAssertion(() => Assert.AreEqual("Must be a whole number.", page.GetDescription(Count).TextContent.Trim()));
        Assert.AreEqual("1.5", page.GetValue(Count));
        page.Click("Start");
        await context.AdvanceAsync(page, 2);
        Assert.IsEmpty(sent);

        await page.ChooseWayAsync(EnemyWay.PercentOfCells);
        Assert.AreEqual("PPO hero 30x30 b20 r5 s3 e1.5%", page.GetValue("Name"));
        var enemies = Start(page).Enemies!;
        Assert.AreEqual(("PercentOfCells", 1.5m, null), (enemies.Way, enemies.Value, enemies.Count));

        void AssertNumbers(params string[] expected) => page.WaitForAssertion(() =>
        {
            var column = page.FindAll($"{Stages} thead th").Select(cell => (cell.QuerySelector("[tabindex]") ?? cell).TextContent.Trim()).ToList().IndexOf("Enemies");
            // Only a stage with enemies has a field.
            Assert.AreSequenceEqual(
                expected,
                page.FindAll($"{Stages} tbody tr").Select(row => row.Children[column]).Select(cell =>
                    cell.QuerySelector("input")?.GetAttribute("value") ?? cell.TextContent.Trim()));
        });
    }

    /// <summary>
    /// Spec 0023, AC-2: typed through the field, also the number that stands there already. Emptying the field and its button set it
    /// back, and then the stages follow the settings again.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task NumberOfAStageIsTypedAndSetBack(bool isEmptied)
    {
        const string field = "Enemies of stage 3";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        page.WaitForAssertion(() => Assert.AreEqual("9", page.GetValue(field)));
        Assert.AreEqual("at most 50", page.GetDescription(field).TextContent.Trim());
        Assert.IsEmpty(page.GetInputs("Enemies of stage 1"));
        var asked = GetProposals(context).Length;

        await page.GetInput(field).InputAsync("9");
        page.WaitForAssertion(() => Assert.AreEqual("typed, at most 50", page.GetDescription(field).TextContent.Trim()));
        Assert.EndsWith("e3sm", page.GetValue("Name")!);
        await page.SetAsync(Count, "4");
        page.WaitForAssertion(() => Assert.AreEqual("4", page.GetValue("Enemies of stage 2")));
        Assert.AreEqual("9", page.GetValue(field));
        Assert.HasCount(asked, GetProposals(context));
        await page.SetAsync(field, "51");
        page.WaitForAssertion(() => Assert.AreEqual("Must be 1 to 50.", page.GetDescription(field).TextContent.Trim()));
        page.Click("Start");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        if (isEmptied)
        {
            await page.SetAsync(field, "");
        }
        else
        {
            page.Click("Calculate the enemies of stage 3 again");
        }

        page.WaitForAssertion(() => Assert.AreEqual("12", page.GetValue(field)));
        page.WaitForAssertion(() => Assert.HasCount(asked + 1, GetProposals(context)));
        page.WaitForAssertion(() => Assert.AreEqual("at most 50", page.GetDescription(field).TextContent.Trim()));
        Assert.EndsWith("e4s", page.GetValue("Name")!);

        // Nothing else has changed, so the field does not stay empty although its number is the same as before.
        await page.SetAsync(field, "");
        page.WaitForAssertion(() => Assert.AreEqual("12", page.GetValue(field)));
        Assert.IsNull(Start(page).Stages![2]!.EnemyCount);
    }

    /// <summary>Spec 0023, TD-2: the button goes, so the field gets the focus that the button has or is just getting.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FieldHasTheFocusAfterItsNumberIsSetBack(bool isEmptied)
    {
        const string field = "Enemies of stage 3";
        const string button = "Calculate the enemies of stage 3 again";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        page.WaitForAssertion(() => Assert.AreEqual("9", page.GetValue(field)));
        // Read now: bUnit writes it only the first time that an element is drawn.
        var target = page.GetInput(field).GetAttribute("blazor:elementreference");
        Assert.IsFalse(string.IsNullOrEmpty(target));
        await page.SetAsync(field, "7");

        // While the number is typed, the button can have the focus.
        await page.GetButton(button).FocusInAsync(new());
        Assert.IsEmpty(GetFocused());

        if (isEmptied)
        {
            await page.SetAsync(field, "");
            await page.GetInput(field).FocusInAsync(new());
        }
        else
        {
            page.Click(button);
        }

        page.WaitForAssertion(() => Assert.AreSequenceEqual([target], GetFocused()));
        page.WaitForAssertion(() => Assert.AreEqual("9", page.GetValue(field)));
        Assert.IsEmpty(page.FindAll($"button[aria-label='{button}']"));

        string[] GetFocused() =>
        [
            .. context.JSInterop.Invocations
                .Where(call => call.Identifier.EndsWith("domWrapper.focus", StringComparison.Ordinal))
                .Select(call => ((ElementReference)call.Arguments[0]!).Id),
        ];
    }

    [TestMethod]
    public async Task TextThatIsNoNumberStaysWithItsErrorUntilItIsSetBack()
    {
        const string field = "Enemies of stage 2";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        page.WaitForAssertion(() => Assert.AreEqual("3", page.GetValue(field)));

        await page.SetAsync(field, "many");
        page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput(field).GetAttribute("aria-invalid")));
        await page.SetAsync("Vision radius", "6");
        page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput(field).GetAttribute("aria-invalid")));
        page.Click("Start");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        page.Click("Calculate the enemies of stage 2 again");
        page.WaitForAssertion(() => Assert.AreEqual(
            ("3", "false"), (page.GetValue(field), page.GetInput(field).GetAttribute("aria-invalid"))));
        Assert.IsNull(Start(page).Stages![1]!.EnemyCount);
    }

    /// <summary>Spec 0023: Simulation refuses them with a code of its own.</summary>
    [TestMethod]
    [DataRow("enemies.value", Count)]
    [DataRow("enemies.distance", Distance)]
    [DataRow("stages[1].enemyCount", "Enemies of stage 2")]
    public async Task RefusalOfSimulationStandsAtItsField(string field, string label)
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused(field, "Not this.", ErrorCodes.InvalidEpisodeSetup);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync(Count, "3");
        page.WaitForAssertion(() => Assert.AreEqual("3", page.GetValue("Enemies of stage 2")));
        await page.SetAsync("Enemies of stage 2", "5");

        page.Click("Start");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(label).TextContent.Trim()));
    }

    /// <summary>The form begins with another way.</summary>
    private static async Task<IRenderedComponent<MainLayout>> RenderWithFixedNumberAsync(UiTestContext context)
    {
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        return page;
    }

    private static StartTrainingStageDto Stage(int width, int height, int episodes, int turns, bool withEnemies) => new()
    {
        Width = width, Height = height, Episodes = episodes, MaxTurns = turns, WithEnemies = withEnemies,
    };

    private static string[] GetProposals(UiTestContext context) =>
        [.. context.Api.Calls.Where(call => call.StartsWith("propose", StringComparison.Ordinal))];

    private static void AssertShown(IRenderedComponent<MainLayout> page, params string[] labels)
    {
        foreach (var label in labels)
        {
            Assert.HasCount(1, page.GetInputs(label), label);
        }
    }

    private static void AssertHidden(IRenderedComponent<MainLayout> page, params string[] labels)
    {
        foreach (var label in labels)
        {
            Assert.IsEmpty(page.GetInputs(label), label);
        }
    }

    private static async Task SetAsync(IRenderedComponent<MainLayout> page, params (string Label, string Text)[] values)
    {
        foreach (var (label, text) in values)
        {
            await page.SetAsync(label, text);
        }
    }

    private static Task ChooseModeAsync(IRenderedComponent<MainLayout> page, string mode)
    {
        var field = page.FindComponents<MudSelect<string>>()
            .Single(select => select.FindAll("input[aria-label='Who learns']").Count == 1);
        return page.InvokeAsync(() => field.Instance.SelectOption(mode));
    }

    private StartTrainingDto Start(IRenderedComponent<MainLayout> page)
    {
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        return sent.Single();
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, TestData.EnemyModel]);
        context.Api.ProposedStages = (query, _) => Task.FromResult(
            (query.EnemyValue ?? query.EnemyCount) is null or 0 ? TestData.ProposedStages : query.Learns == "Hero" ? ForHero : ForEnemies);
        context.Api.StartTraining = (training, _, _) =>
        {
            sent.Add(training);
            return Task.FromResult(new TrainingStartedDto(3, "Mine", 5));
        };
        return context;
    }
}
