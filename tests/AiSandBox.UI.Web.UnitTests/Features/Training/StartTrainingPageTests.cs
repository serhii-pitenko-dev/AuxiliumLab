using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>AC-20 of spec 0013.</summary>
[TestClass]
public sealed class StartTrainingPageTests
{
    private const string Stages = ".new-stages";
    private const string Command = "docker compose up -d --wait";

    private readonly List<(StartTrainingDto Training, string Key)> sent = [];

    [TestMethod]
    public async Task TableFollowsTheLargestMapAndKeepsTypedNumbers()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        Assert.HasCount(3, page.GetRows(Stages));

        await ChooseMapAsync(page, 50);
        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(Stages)));
        await page.SetAsync("Episodes on 20x20", "500");
        await page.SetAsync("Turns on 50x50", "1234");
        await ChooseMapAsync(page, 20);
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        Assert.AreEqual("500", page.GetValue("Episodes on 20x20"));
        await ChooseMapAsync(page, 50);

        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(Stages)));
        Assert.AreEqual("500", page.GetValue("Episodes on 20x20"));
        Assert.AreEqual("1234", page.GetValue("Turns on 50x50"));
    }

    [TestMethod]
    public async Task CalculatedValuesFollowEveryField()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        AssertCalculated(page, 0, "600", "-0.00167", "2,048", "8");
        AssertCalculated(page, 2, "1,800", "-0.000556", "5,400", "3");

        await page.SetAsync("Turns on 10x10", "1000");
        AssertCalculated(page, 0, "3,000", "-0.000333", "9,000", "1");
        await page.SetAsync("Actor speed, steps per turn", "1");
        AssertCalculated(page, 0, "1,000", "-0.001", "3,000", "5");
        await page.SetAsync("Minus: whole episode without the exit", "-2");
        AssertCalculated(page, 0, "1,000", "-0.002", "3,000", "5");
        Assert.AreEqual("0", page.Find(".halfway-reward").TextContent);
        await page.SetAsync("Plus: reward for the exit", "4.5");
        Assert.AreEqual("3.5", page.Find(".halfway-reward").TextContent);
    }

    [TestMethod]
    public async Task SpeedCanMakeTheTurnsOfAStageWrong()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Turns on 10x10", "5000");
        Assert.DoesNotContain("Turns x speed must be", page.Markup);

        await page.SetAsync("Actor speed, steps per turn", "5");

        page.WaitForAssertion(() => Assert.Contains("Turns x speed must be at most 20,000.", page.Markup));
        page.Click("Start");
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    public async Task StartSendsTheFieldsAndOpensTheTraining()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await ChooseMapAsync(page, 20);
        await page.SetAsync("Name", "Mine");
        await page.SetAsync("Episodes on 20x20", "300");

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var training = sent.Single().Training;
        Assert.AreEqual(("Mine", 20, 20, 3, 5), (
            training.Name, training.LargestMap, training.BlockSharePercent, training.ActorSpeed, training.VisionRadius));
        Assert.AreEqual((1m, -1m, 80, null), (
            training.ExitReward, training.Penalty, training.ThresholdPercent, training.Seed));
        Assert.AreSequenceEqual(
            [
                new StartTrainingStageDto { Side = 10, Episodes = 10_000, MaxTurns = 200 },
                new StartTrainingStageDto { Side = 20, Episodes = 300, MaxTurns = 400 },
            ],
            training.Stages!);
        page.WaitForAssertion(() => Assert.EndsWith("/trainings/7", GetNavigation(context).Uri));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EpisodesPerStageAreAppliedWhenTheFieldIsLeftOrWithEnter(bool isEnter)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Episodes on 10x10", "300");

        await page.SetAsync("Episodes per stage", "20000");
        Assert.AreEqual("300", page.GetValue("Episodes on 10x10"));
        await (isEnter
            ? page.GetInput("Episodes per stage").KeyUpAsync(new KeyboardEventArgs { Key = "Enter" })
            : page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs()));
        Assert.AreEqual("20000", page.GetValue("Episodes on 10x10"));
        Assert.AreEqual("20000", page.GetValue("Episodes on 30x30"));

        await page.SetAsync("Episodes on 20x20", "500");
        await page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs());
        Assert.AreEqual("500", page.GetValue("Episodes on 20x20"));
    }

    [TestMethod]
    [DataRow("99", 0)]
    [DataRow("200", 1)]
    public async Task StartAppliesTheEpisodesPerStageOrRefusesThem(string text, int starts)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Episodes per stage", text);

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(starts, sent));
        Assert.IsTrue(sent.All(start => start.Training.Stages!.All(stage => stage!.Episodes == 200)));
        Assert.AreEqual(starts == 0 ? "10000" : "200", page.GetValue("Episodes on 10x10"));
    }

    [TestMethod]
    public async Task NameFollowsTheSettingsUntilItIsChanged()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        Assert.AreEqual("PPO 30x30 b20 r5", page.GetValue("Name"));

        // Emptied, although its value has not changed since the page was opened.
        await page.SetAsync("Name", "");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r5", page.GetValue("Name")));
        await page.SetAsync("Vision radius", "7");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r7", page.GetValue("Name")));
        await page.SetAsync("Name", "Mine");
        await page.SetAsync("Vision radius", "8");
        Assert.AreEqual("Mine", page.GetValue("Name"));
        await page.SetAsync("Name", "");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r8", page.GetValue("Name")));

        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent.Single().Training.Name);
    }

    [TestMethod]
    public async Task TypedNameThatMatchesLaterIsSent()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Name", "PPO 30x30 b20 r7");
        await page.SetAsync("Vision radius", "7");

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual("PPO 30x30 b20 r7", sent.Single().Training.Name);
    }

    /// <summary>AC-10 of spec 0010: a stage that a smaller map hides keeps its own number, but gets a new common one.</summary>
    [TestMethod]
    public async Task EpisodesPerStageReachHiddenStagesAndTheTableIsSent()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await ChooseMapAsync(page, 50);
        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(Stages)));
        await page.SetAsync("Episodes on 40x40", "700");
        await HideAndShowAsync();
        Assert.AreEqual("700", page.GetValue("Episodes on 40x40"));

        await HideAndShowAsync(async () =>
        {
            await page.SetAsync("Episodes per stage", "20000");
            await page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs());
        });
        await page.SetAsync("Episodes on 50x50", "900");
        await HideAndShowAsync();

        string[] table = GetEpisodes(page, stages: 5);
        Assert.AreSequenceEqual(["20000", "20000", "20000", "20000", "900"], table);
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual(table, sent.Single().Training.Stages!.Select(stage => $"{stage!.Episodes}"));

        async Task HideAndShowAsync(Func<Task>? whileHidden = null)
        {
            await ChooseMapAsync(page, 20);
            page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
            await (whileHidden?.Invoke() ?? Task.CompletedTask);
            await ChooseMapAsync(page, 50);
            page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(Stages)));
        }
    }

    [TestMethod]
    [DataRow("99")]
    [DataRow("1000001")]
    [DataRow("")]
    [DataRow("many")]
    public async Task WrongEpisodesPerStageChangeNoStage(string wrong)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Episodes on 20x20", "300");

        await page.SetAsync("Episodes per stage", wrong);
        await page.GetInput("Episodes per stage").KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        await page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs());

        Assert.AreEqual("true", page.GetInput("Episodes per stage").GetAttribute("aria-invalid"));
        Assert.AreSequenceEqual(
            ["10000", "300", "10000"],
            GetEpisodes(page, stages: 3));
        page.Click("Start");
        await context.AdvanceAsync(page, 2);
        Assert.IsEmpty(sent);
    }

    /// <summary>AC-11 of spec 0010.</summary>
    [TestMethod]
    public async Task UnchangedNameFollowsEverySettingAndIsNotSent()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();

        await ChooseMapAsync(page, 50);
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x50 b20 r5", page.GetValue("Name")));
        await page.SetAsync("Block share, %", "35");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x50 b35 r5", page.GetValue("Name")));
        await page.SetAsync("Vision radius", "8");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x50 b35 r8", page.GetValue("Name")));
        Assert.Contains("The number of the training is added", page.Markup);

        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent.Single().Training.Name);
    }

    [TestMethod]
    public async Task ChangedNameIsKeptWhateverIsSetAndSentAsTyped()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Name", "PPO 30x30 b20 r5 slow");

        await ChooseMapAsync(page, 20);
        await page.SetAsync("Block share, %", "35");
        await page.SetAsync("Vision radius", "8");

        Assert.AreEqual("PPO 30x30 b20 r5 slow", page.GetValue("Name"));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual("PPO 30x30 b20 r5 slow", sent.Single().Training.Name);
    }

    [TestMethod]
    public async Task DefaultNameThatIsTypedBackFollowsAgainAndIsNotSent()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Name", "Mine");

        await page.SetAsync("Name", "PPO 30x30 b20 r5");
        await page.SetAsync("Block share, %", "10");

        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b10 r5", page.GetValue("Name")));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent.Single().Training.Name);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("Mine")]
    public async Task ErrorOfTheServerAboutTheNameIsShownAtItsField(string? name)
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused("name", "Not this name.");
        var page = context.RenderPage<StartTrainingPage>();
        if (name is not null)
        {
            await page.SetAsync("Name", name);
        }

        page.Click("Start");

        page.WaitForAssertion(() => Assert.Contains("Not this name.", GetNameField()));
        await page.SetAsync("Name", "Another");
        page.WaitForAssertion(() => Assert.DoesNotContain("Not this name.", GetNameField()));

        string GetNameField() => page.FindComponents<MudTextField<string>>().Single(field => field.Instance.Label == "Name").Markup;
    }

    [TestMethod]
    public async Task RemarkSaysThatTheEpisodesAreAMinimum()
    {
        await using var context = CreateContext();

        var page = context.RenderPage<StartTrainingPage>();

        Assert.Contains("The number of episodes is a minimum: the last rollout is played to its end.", page.Markup);
    }

    [TestMethod]
    public async Task WithoutTheTrainerItsCommandIsShownAndTheRefusalIsSaid()
    {
        await using var context = CreateContext();
        var status = HealthDto.Unhealthy;
        context.Api.TrainerHealth = _ => Task.FromResult(new HealthDto(status));
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            throw new ApiException(ErrorCodes.TrainerNotAvailable, 503);
        };
        var page = context.RenderPage<StartTrainingPage>();
        page.WaitForAssertion(() => Assert.Contains(Command, page.Markup));

        page.Click("Start");

        page.WaitForAssertion(() => Assert.Contains("Refused: The trainer cannot be reached", page.Markup));
        await context.AdvanceAsync(page, 4);
        Assert.HasCount(1, sent);
        // Host itself is there.
        Assert.IsEmpty(page.FindAll(".unavailable-bar"));

        status = HealthDto.Healthy;
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.DoesNotContain(Command, page.Markup));
        Assert.IsFalse(page.GetButton("Start").IsDisabled());
    }

    [TestMethod]
    public async Task StartWithoutAnAnswerIsRepeatedWithItsKeyAndNeverChanged()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            throw TestData.Lost();
        };
        var page = context.RenderPage<StartTrainingPage>();

        page.Click("Start");
        for (var tries = 1; tries < 4; tries++)
        {
            var made = tries;
            Assert.IsTrue(SpinWait.SpinUntil(() => sent.Count >= made, TimeSpan.FromSeconds(30)));
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(4)));
        }

        page.WaitForAssertion(() => Assert.IsTrue(page.HasButton("Try again")));
        Assert.HasCount(4, sent);
        Assert.IsTrue(page.GetButton("Start").IsDisabled());
        Assert.IsTrue(page.GetInput("Name").IsDisabled());

        StartAll(context);
        page.Click("Try again");

        page.WaitForAssertion(() => Assert.HasCount(5, sent));
        Assert.HasCount(1, sent.Select(start => start.Key).Distinct().ToList());
        Assert.HasCount(1, sent.Select(start => start.Training).Distinct().ToList());
        page.WaitForAssertion(() => Assert.EndsWith("/trainings/7", GetNavigation(context).Uri));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LeavingAsksWhileTheStartIsNotConfirmed(bool isConfirmed)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        Assert.IsFalse(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            throw TestData.Lost();
        };
        page.Click("Start");
        for (var tries = 1; tries < 4; tries++)
        {
            var made = tries;
            Assert.IsTrue(SpinWait.SpinUntil(() => sent.Count >= made, TimeSpan.FromSeconds(30)));
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(4)));
        }

        page.WaitForAssertion(() => Assert.IsTrue(page.HasButton("Try again")));
        Assert.IsTrue(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        await page.InvokeAsync(() => GetNavigation(context).NavigateTo(Routes.Trainings));
        page.WaitForElement(".mud-dialog");
        page.ClickDialog(isConfirmed ? "Leave" : "Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        // Not LocationChanged: the test double raises it on another thread, where a component of MudBlazor throws.
        var history = GetNavigation(context).History;
        Assert.IsTrue(SpinWait.SpinUntil(() => history.Count == 1, TimeSpan.FromSeconds(30)));
        Assert.AreEqual(isConfirmed ? NavigationState.Succeeded : NavigationState.Prevented, history.Single().State);
    }

    [TestMethod]
    public async Task GivenUpStartUnlocksTheFormAndTheNextOneHasANewKey()
    {
        await using var context = CreateContext();
        // The second answer is no retry any more, but the first one stays unknown.
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            throw sent.Count == 1 ? TestData.Lost() : TestData.Refused("seed", "No.");
        };
        var page = context.RenderPage<StartTrainingPage>();
        page.Click("Start");
        Assert.IsTrue(SpinWait.SpinUntil(() => sent.Count == 1, TimeSpan.FromSeconds(30)));
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        page.WaitForAssertion(() => Assert.IsTrue(page.HasButton("Give up")));

        page.Click("Give up");
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Start").IsDisabled()));
        StartAll(context);
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(3, sent));
        Assert.AreEqual(sent[0].Key, sent[1].Key);
        Assert.AreNotEqual(sent[0].Key, sent[2].Key);
    }

    [TestMethod]
    public async Task ErrorOfTheServerIsShownUnderItsFieldUntilItIsChanged()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused("stages[1].maxTurns", "Not this one.");
        var page = context.RenderPage<StartTrainingPage>();

        page.Click("Start");
        page.WaitForAssertion(() => Assert.Contains("Not this one.", page.GetRows(Stages)[1][2]));
        Assert.DoesNotContain("Not this one.", page.GetRows(Stages)[0][2]);

        await page.SetAsync("Turns on 20x20", "399");
        page.WaitForAssertion(() => Assert.DoesNotContain("Not this one.", page.Markup));
    }

    [TestMethod]
    public async Task TakenNameIsAnErrorOfItsField()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw new ApiException(ErrorCodes.TrainingNameTaken, 409);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Name", "Mine");

        page.Click("Start");

        page.WaitForAssertion(() => Assert.Contains(
            ErrorTexts.Get(ErrorCodes.TrainingNameTaken),
            page.FindComponents<MudTextField<string>>().Single(field => field.Instance.Label == "Name").Markup));
    }

    private static UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        return context;
    }

    private void StartAll(UiTestContext context) =>
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            return Task.FromResult(new TrainingStartedDto(7, "PPO", 5));
        };

    private static BunitNavigationManager GetNavigation(UiTestContext context) =>
        (BunitNavigationManager)context.Services.GetRequiredService<NavigationManager>();

    /// <summary>What the table has, in the order of the stages.</summary>
    private static string[] GetEpisodes(IRenderedComponent<MainLayout> page, int stages) =>
        [.. Enumerable.Range(1, stages).Select(stage => page.GetValue($"Episodes on {stage * 10}x{stage * 10}")!)];

    private static Task ChooseMapAsync(IRenderedComponent<MainLayout> page, int side) =>
        page.InvokeAsync(() => page.FindComponent<MudSelect<int>>().Instance.ValueChanged.InvokeAsync(side));

    private static void AssertCalculated(IRenderedComponent<MainLayout> page, int row, params string[] expected) =>
        page.WaitForAssertion(() => Assert.AreSequenceEqual(expected, page.GetRows(Stages)[row][3..]));
}
