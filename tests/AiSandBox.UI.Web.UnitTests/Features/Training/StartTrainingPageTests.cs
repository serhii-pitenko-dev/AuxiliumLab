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
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>AC-20 of spec 0013, and what spec 0015 changes: the user makes the list of the stages.</summary>
[TestClass]
public sealed class StartTrainingPageTests
{
    private const string Stages = ".new-stages";
    private const string Command = "docker compose up -d --wait";

    private readonly List<(StartTrainingDto Training, string Key)> sent = [];

    /// <summary>AC-9 of spec 0015.</summary>
    [TestMethod]
    public async Task RowsAreAddedRemovedAndSentInTheirOrder()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        Assert.HasCount(3, page.GetRows(Stages));

        page.Click("Add below stage 1");
        page.WaitForAssertion(() => Assert.HasCount(4, page.GetRows(Stages)));
        await page.SetAsync("Width of stage 2", "55");
        Assert.AreEqual("10", page.GetValue("Width of stage 1"));
        page.Click("Remove stage 1");
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.AreEqual("55", page.GetValue("Width of stage 1"));

        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual(
            ["55x10 200", "20x20 400", "30x30 600"],
            sent.Single().Training.Stages!.Select(stage => $"{stage!.Width}x{stage.Height} {stage.MaxTurns}"));
    }

    [TestMethod]
    public async Task ButtonsAreDisabledAtTheLimitsOfTheList()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        for (var count = 3; count < 10; count++)
        {
            Assert.IsFalse(page.GetButton("Add below stage 1").IsDisabled());
            page.Click("Add below stage 1");
        }

        Assert.HasCount(10, page.GetRows(Stages));
        Assert.IsTrue(page.GetButton("Add below stage 10").IsDisabled());
        for (var count = 10; count > 1; count--)
        {
            Assert.IsFalse(page.GetButton("Remove stage 1").IsDisabled());
            page.Click("Remove stage 1");
        }

        Assert.AreEqual("30", page.GetValue("Width of stage 1"));
        Assert.IsTrue(page.GetButton("Remove stage 1").IsDisabled());
    }

    /// <summary>A row that was removed with its errors, and a wrong size for the proposal, do not hinder the start.</summary>
    [TestMethod]
    public async Task OnlyTheRowsThatAreThereAreChecked()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Width of stage 2", "1");
        await page.SetAsync("Width", "151");
        Assert.IsTrue(page.GetButton("Propose stages").IsDisabled());
        page.Click("Start");
        Assert.IsEmpty(sent);

        page.Click("Remove stage 2");
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    [TestMethod]
    public async Task ProposalReplacesTheRowsAndLocksTheFormUntilThen()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        var answer = new TaskCompletionSource<IReadOnlyList<ProposedStageDto>>();
        context.Api.ProposedStages = (_, _) => answer.Task;
        await page.SetAsync("Width", "50");
        await page.SetAsync("Height", "10");
        await page.SetAsync("Hero speed", "4");
        await page.SetAsync("Episodes per stage", "500");
        Assert.HasCount(3, page.GetRows(Stages));
        Assert.AreEqual("PPO 30x30 b20 r5 s4", page.GetValue("Name"));

        page.Click("Propose stages");

        page.WaitForAssertion(() => Assert.IsTrue(page.GetButton("Start").IsDisabled()));
        Assert.IsTrue(page.GetInput("Width of stage 1").IsDisabled());
        Assert.IsTrue(page.GetInput("Width").IsDisabled());
        Assert.IsTrue(page.GetButton("Add below stage 1").IsDisabled());
        Assert.AreEqual("propose 50x10 4", context.Api.Calls[^1]);
        await page.InvokeAsync(() => answer.SetResult([new(25, 10, 10_000, 500, false, 0), new(50, 10, 10_000, 1000, false, 0)]));

        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Stages)));
        Assert.AreEqual(("50", "500"), (page.GetValue("Width of stage 2"), page.GetValue("Episodes of stage 2")));
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x10 b20 r5 s4", page.GetValue("Name")));
        Assert.IsFalse(page.GetButton("Start").IsDisabled());
    }

    [TestMethod]
    public async Task FailedProposalKeepsTheRowsAndIsShown()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Turns of stage 2", "77");
        context.Api.ProposedStages = (_, _) => throw new ApiException(ErrorCodes.Unexpected, 500);

        page.Click("Propose stages");

        page.WaitForAssertion(() => Assert.Contains("No stages were proposed:", page.Markup));
        Assert.AreEqual("77", page.GetValue("Turns of stage 2"));
        Assert.IsFalse(page.GetButton("Start").IsDisabled());
    }

    [TestMethod]
    public async Task FirstStagesAreAskedForUntilTheyAreThere()
    {
        await using var context = CreateContext();
        context.Api.ProposedStages = (_, _) => throw new ApiException(ErrorCodes.Unexpected, 500);
        var page = context.RenderPage<StartTrainingPage>();
        Assert.IsTrue(page.GetButton("Start").IsDisabled());

        context.Api.ProposedStages = (_, _) => Task.FromResult(TestData.ProposedStages);
        await context.AdvanceAsync(page, 5);

        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "options").ToList());
    }

    [TestMethod]
    public async Task CalculatedValuesFollowEveryField()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        AssertCalculated(page, 0, "600", "-0.00167", "2,048", "8");
        AssertCalculated(page, 2, "1,800", "-0.000556", "5,400", "3");

        await page.SetAsync("Turns of stage 1", "1000");
        AssertCalculated(page, 0, "3,000", "-0.000333", "9,000", "1");
        await page.SetAsync("Hero speed", "1");
        AssertCalculated(page, 0, "1,000", "-0.001", "3,000", "5");
        await page.SetAsync("Minus: no exit, for all steps of the longest episode together", "-2");
        AssertCalculated(page, 0, "1,000", "-0.002", "3,000", "5");
        Assert.AreEqual("0", page.Find(".halfway-reward").TextContent);
        await page.SetAsync("Plus: reward for the exit", "4.5");
        Assert.AreEqual("3.5", page.Find(".halfway-reward").TextContent);
    }

    /// <summary>Spec 0023, AC-19 and AC-20.</summary>
    [TestMethod]
    public async Task PriceOfAHitShowsItsHighestCostOrItsError()
    {
        const string price = "Minus: for each hit into a wall";
        const string cost = ".highest-wall-cost";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        Assert.AreEqual("0", page.GetValue(price));
        Assert.IsEmpty(page.FindAll(cost));
        Assert.Contains("without hits into a wall", page.Markup);

        await page.SetAsync(price, "-0.005");
        await page.SetAsync("Turns of stage 1", "1000");
        Assert.AreEqual("at worst -15 per episode (1,000 turns x speed 3)", page.Find(cost).TextContent);

        foreach (var (wrong, error) in new[]
        {
            ("-1.0001", "Must be -1 to 0."), ("0.1", "Must be -1 to 0."), ("-0.00001", "4 decimals"),
        })
        {
            await page.SetAsync(price, wrong);
            page.WaitForAssertion(() => Assert.Contains(error, page.Markup, wrong));
            Assert.IsEmpty(page.FindAll(cost));
        }
    }

    [TestMethod]
    public async Task SpeedCanMakeTheTurnsOfAStageWrong()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Turns of stage 1", "5000");
        Assert.DoesNotContain("Turns x speed must be", page.Markup);

        await page.SetAsync("Hero speed", "5");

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
        page.Click("Remove stage 3");
        await page.SetAsync("Episodes of stage 2", "300");
        await page.SetAsync("Name", "Mine");

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var training = sent.Single().Training;
        Assert.AreEqual(("Mine", 20, 3, 5), (
            training.Name, training.BlockSharePercent, training.ActorSpeed, training.VisionRadius));
        Assert.AreEqual((1m, -1m, 55, null), (
            training.ExitReward, training.Penalty, training.ThresholdPercent, training.Seed));
        Assert.AreSequenceEqual(
            [
                new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 10_000, MaxTurns = 200 },
                new StartTrainingStageDto { Width = 20, Height = 20, Episodes = 300, MaxTurns = 400 },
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
        await page.SetAsync("Episodes of stage 1", "300");

        await page.SetAsync("Episodes per stage", "20000");
        Assert.AreEqual("300", page.GetValue("Episodes of stage 1"));
        await (isEnter
            ? page.GetInput("Episodes per stage").KeyUpAsync(new KeyboardEventArgs { Key = "Enter" })
            : page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs()));
        Assert.AreEqual("20000", page.GetValue("Episodes of stage 1"));
        Assert.AreEqual("20000", page.GetValue("Episodes of stage 3"));

        await page.SetAsync("Episodes of stage 2", "500");
        await page.GetInput("Episodes per stage").BlurAsync(new FocusEventArgs());
        Assert.AreEqual("500", page.GetValue("Episodes of stage 2"));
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
        Assert.AreEqual(starts == 0 ? "10000" : "200", page.GetValue("Episodes of stage 1"));
    }

    [TestMethod]
    public async Task NameFollowsTheSettingsAlsoAfterOneWasTyped()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        Assert.AreEqual("PPO 30x30 b20 r5 s3", page.GetValue("Name"));

        // Emptied, although its value has not changed since the page was opened.
        await page.SetAsync("Name", "");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r5 s3", page.GetValue("Name")));
        await page.SetAsync("Vision radius", "7");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r7 s3", page.GetValue("Name")));
        await page.SetAsync("Name", "Mine");
        await page.SetAsync("Vision radius", "8");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r8 s3", page.GetValue("Name")));
        await page.SetAsync("Name", "Mine");
        await page.SetAsync("Name", "");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r8 s3", page.GetValue("Name")));

        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent.Single().Training.Name);
    }

    [TestMethod]
    [DataRow("Mine")]
    [DataRow("PPO 30x30 b20 r5 s3")]
    public async Task NameTypedLastIsSentAsTypedAlsoAfterARefusedStart(string name)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused("visionRadius", "Not this one.");
        await page.SetAsync("Vision radius", "7");
        await page.SetAsync("Vision radius", "5");
        await page.GetInput("Name").InputAsync(name);
        await page.SetAsync("Name", name);
        page.Click("Start");
        page.WaitForAssertion(() => Assert.Contains("Not this one.", page.Markup));
        Assert.AreEqual(name, page.GetValue("Name"));

        StartAll(context);
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(name, sent.Single().Training.Name);
    }

    /// <summary>AC-9 of spec 0021.</summary>
    [TestMethod]
    public async Task KeptNameIsChangedByNoSettingUntilItIsSwitchedOff()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Name", "Mine");
        Assert.Contains("The next change of a setting replaces it", page.Markup);
        await KeepAsync(true);
        Assert.Contains("Your name is kept", page.Markup);

        await page.SetAsync("Vision radius", "8");
        await page.SetAsync("Width of stage 3", "50");
        await page.SetAsync("Enemies: the value", "2");
        Assert.AreEqual("Mine", page.GetValue("Name"));

        await page.SetAsync("Name", "");
        page.WaitForAssertion(() => Assert.Contains("Enter a name or switch off Keep my name", page.Markup));
        page.Click("Start");
        Assert.IsEmpty(sent);

        await KeepAsync(false);
        page.WaitForAssertion(() => Assert.StartsWith("PPO hero ", page.GetValue("Name")!));
        page.WaitForAssertion(() => Assert.DoesNotContain("Enter a name", page.Markup));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent.Single().Training.Name);

        Task KeepAsync(bool isOn) => page.GetInput("Keep my name").ChangeAsync(isOn);
    }

    /// <summary>AC-9 of spec 0021: a typed name that is the automatic one belongs to the user only with "Keep my name".</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TypedNameThatIsTheAutomaticOneIsKeptOnlyOnRequest(bool isKept)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartTrainingPage>();
        page.WaitForAssertion(() => Assert.StartsWith("PPO 30x30 ", page.GetValue("Name")!));
        var name = page.GetValue("Name")!;
        await page.SetAsync("Name", name);
        if (isKept)
        {
            await page.GetInput("Keep my name").ChangeAsync(true);
        }

        await page.SetAsync("Vision radius", "8");

        page.WaitForAssertion(() => Assert.AreEqual(isKept, page.GetValue("Name") == name));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(isKept ? name : null, sent.Single().Training.Name);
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
        await page.SetAsync("Episodes of stage 2", "300");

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

        await page.SetAsync("Width of stage 1", "50");
        await page.SetAsync("Height of stage 1", "20");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x20 b20 r5 s3", page.GetValue("Name")));
        await page.SetAsync("Block share, %", "35");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x20 b35 r5 s3", page.GetValue("Name")));
        await page.SetAsync("Vision radius", "8");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 50x20 b35 r8 s3", page.GetValue("Name")));
        Assert.Contains("The number of the training is added", page.Markup);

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

        string GetNameField() => page.FindComponents<MudTextField<string>>()
            .Single(field => field.FindAll("input[aria-label='Name']").Count == 1).Markup;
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

        if (!isConfirmed)
        {
            page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        }

        // Neither LocationChanged nor, after leaving, the closed dialog: the test double can raise the event on another thread.
        // There the provider of the dialogs of MudBlazor throws, and sometimes loses the drawing that takes the dialog away.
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
        page.WaitForAssertion(() => Assert.Contains("Not this one.", page.GetRows(Stages)[1][4]));
        Assert.DoesNotContain("Not this one.", page.GetRows(Stages)[0][4]);

        await page.SetAsync("Turns of stage 2", "399");
        page.WaitForAssertion(() => Assert.DoesNotContain("Not this one.", page.Markup));
    }

    /// <summary>AC-9 of spec 0015: of two equal rows only the second is changed and refused, then the first is removed.</summary>
    [TestMethod]
    public async Task ValueAndErrorStayWithTheirRow()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (training, key, _) =>
        {
            sent.Add((training, key));
            throw TestData.Refused("stages[1].maxTurns", "Not this one.");
        };
        var page = context.RenderPage<StartTrainingPage>();
        page.Click("Add below stage 1");
        page.WaitForAssertion(() => Assert.HasCount(4, page.GetRows(Stages)));
        await page.SetAsync("Turns of stage 2", "150");
        Assert.AreEqual("200", page.GetValue("Turns of stage 1"));

        page.Click("Start");
        page.WaitForAssertion(() => Assert.AreSequenceEqual([1], FindRefused()));
        Assert.AreSequenceEqual(["10x10 200", "10x10 150", "20x20 400", "30x30 600"], GetSent(0));
        page.Click("Remove stage 1");

        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.AreSequenceEqual([0], FindRefused());
        Assert.AreSequenceEqual(["150", "400", "600"], GetTurns());

        // A row that is new above or below it changes nothing about it either.
        page.Click("Add below stage 1");
        page.WaitForAssertion(() => Assert.HasCount(4, page.GetRows(Stages)));
        Assert.AreSequenceEqual([0], FindRefused());
        Assert.AreSequenceEqual(["150", "150", "400", "600"], GetTurns());
        page.Click("Remove stage 2");
        StartAll(context);
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreSequenceEqual(["10x10 150", "20x20 400", "30x30 600"], GetSent(1));

        int[] FindRefused() =>
        [
            .. page.GetRows(Stages).Index()
                .Where(row => row.Item.Any(cell => cell.Contains("Not this one.", StringComparison.Ordinal)))
                .Select(row => row.Index),
        ];

        string[] GetTurns() =>
            [.. Enumerable.Range(1, page.GetRows(Stages).Length).Select(stage => page.GetValue($"Turns of stage {stage}")!)];

        string[] GetSent(int start) =>
            [.. sent[start].Training.Stages!.Select(stage => $"{stage!.Width}x{stage.Height} {stage.MaxTurns}")];
    }

    [TestMethod]
    public async Task ProposalRemovesTheErrorOfTheServer()
    {
        await using var context = CreateContext();
        context.Api.StartTraining = (_, _, _) => throw TestData.Refused("stages[1].maxTurns", "Not this one.");
        var page = context.RenderPage<StartTrainingPage>();
        page.Click("Start");
        page.WaitForAssertion(() => Assert.Contains("Not this one.", page.Markup));

        page.Click("Propose stages");

        page.WaitForAssertion(() => Assert.DoesNotContain("Not this one.", page.Markup));
        Assert.HasCount(3, page.GetRows(Stages));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EverythingIsLockedDuringARequestAndTheRowsStayAfterAnError(bool isStart)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        page.Click("Add below stage 2");
        page.WaitForAssertion(() => Assert.HasCount(4, page.GetRows(Stages)));
        await page.SetAsync("Height of stage 3", "44");
        var values = GetValues();
        var answer = new TaskCompletionSource();
        context.Api.StartTraining = async (_, _, _) =>
        {
            await answer.Task;
            throw new ApiException(ErrorCodes.TrainerNotAvailable, 503);
        };
        context.Api.ProposedStages = async (_, _) =>
        {
            await answer.Task;
            throw new ApiException(ErrorCodes.Unexpected, 500);
        };
        string[] buttons = ["Start", "Propose stages", "Add below stage 1", "Remove stage 1", "Add below stage 4", "Remove stage 4"];
        Assert.IsTrue(buttons.All(button => !page.GetButton(button).IsDisabled()));

        page.Click(isStart ? "Start" : "Propose stages");

        page.WaitForAssertion(() => Assert.IsTrue(page.GetButton("Start").IsDisabled()));
        Assert.IsEmpty(buttons.Where(button => !page.GetButton(button).IsDisabled()));
        // 4 rows with 4 fields, the size of the proposal, the episodes per stage, the name and the settings.
        Assert.IsGreaterThan(20, page.FindAll("input").Count);
        Assert.IsEmpty(page.FindAll("input").Where(input => !input.IsDisabled()).Select(input => input.OuterHtml));

        await page.InvokeAsync(answer.SetResult);

        page.WaitForAssertion(() => Assert.IsEmpty(buttons.Where(button => page.GetButton(button).IsDisabled())));
        Assert.AreSequenceEqual(values, GetValues());

        string[] GetValues() => [.. page.FindAll("input").Select(input => input.GetAttribute("value") ?? "")];
    }

    /// <summary>The largest row is the third one at first.</summary>
    [TestMethod]
    public async Task DefaultNameFollowsAChangedOrRemovedLargestRow()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();

        await page.SetAsync("Width of stage 3", "40");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 40x30 b20 r5 s3", page.GetValue("Name")));
        page.Click("Remove stage 3");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 20x20 b20 r5 s3", page.GetValue("Name")));
        await page.SetAsync("Width of stage 2", "10");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 10x20 b20 r5 s3", page.GetValue("Name")));
        await page.SetAsync("Height of stage 2", "10");
        page.WaitForAssertion(() => Assert.AreEqual("PPO 10x10 b20 r5 s3", page.GetValue("Name")));
    }

    [TestMethod]
    public async Task NothingIsProposedForAWrongSpeed()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();

        await page.SetAsync("Hero speed", "11");
        page.WaitForAssertion(() => Assert.IsTrue(page.GetButton("Propose stages").IsDisabled()));
        Assert.IsFalse(page.GetButton("Add below stage 1").IsDisabled());
        await page.SetAsync("Hero speed", "10");

        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Propose stages").IsDisabled()));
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
            page.GetDescription("Name").TextContent));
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
        [.. Enumerable.Range(1, stages).Select(stage => page.GetValue($"Episodes of stage {stage}")!)];

    private static void AssertCalculated(IRenderedComponent<MainLayout> page, int row, params string[] expected) =>
        page.WaitForAssertion(() => Assert.AreSequenceEqual(expected, page.GetRows(Stages)[row][6..10]));
}
