using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Experiments;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, requirements 12, 13 and 16 to 20: the page of an experiment.</summary>
[TestClass]
public sealed class ExperimentPageTests
{
    private const string Table = ".experiment-table";
    private const string Stop = "Stop experiment";
    private const string Delete = "Delete experiment";

    /// <summary>What Host has now. Null: no such experiment.</summary>
    private ExperimentDto? saved = Create(
        ExperimentData.Training(11, TrainingStates.Completed, 3, 0.7, steps: 30) with { ExitReward = 1, Points = 4 },
        ExperimentData.Training(12, TrainingStates.Failed, 1, 0.6, steps: 20) with { ExitReward = 5 },
        ExperimentData.Training(13, TrainingStates.Running) with { ExitReward = 10, Points = 1 },
        ExperimentData.Training(14, TrainingStates.Queued) with { ExitReward = 2.5m }) with
    {
        TimeLeft = new ExperimentTimeLeftDto(420),
    };

    [TestMethod]
    public async Task PageShowsEverythingOfOneAnswer()
    {
        await using var context = CreateContext();
        var page = Render(context);

        Assert.AreEqual("Exits", page.Find("h1").TextContent);
        Assert.StartsWith("Running, 2 of 4 ended, 1 failed. ", page.Find(".experiment-summary").TextContent.Trim());
        Assert.AreEqual("Time left for the whole experiment: roughly 7 min.", page.Find(".experiment-time-left").TextContent);
        Assert.AreSequenceEqual(
            [
                "Variant", "Plus: reward for the exit", "State", "Success, found exits", "Steps to the exit", "Stages", "Running time",
            ],
            page.FindAll($"{Table} thead button").Select(head => head.TextContent.Trim()));
        var rows = page.GetRows(Table);
        Assert.AreSequenceEqual(["1: Exits v1", "1", "Completed", "70.0%", "30.0", "3 of 3", "2 min 5 s"], rows[0]);
        Assert.AreSequenceEqual(["2: Exits v2", "5", "Failed", "60.0%", "20.0", "1 of 3", "2 min 5 s"], rows[1]);
        Assert.AreSequenceEqual(["3: Exits v3", "10", "Running, stage 1 of 3", "—", "—", "0 of 3", "2 min 5 s"], rows[2]);
        Assert.AreSequenceEqual(["4: Exits v4", "2.5", "Queued", "—", "—", "0 of 3", "2 min 5 s"], rows[3]);
        Assert.AreSequenceEqual(
            ["/trainings/11", "/trainings/12", "/trainings/13", "/trainings/14"],
            page.FindAll($"{Table} tbody a").Select(link => link.GetAttribute("href")));
        Assert.Contains(ExperimentTexts.ChanceRemark, page.Markup);
        Assert.Contains("The sum of the rewards is not shown", page.GetExplanation(GetHeader(page, "Success, found exits")));
        Assert.HasCount(3, page.GetRows(".experiment-stages"));
        Assert.IsEmpty(page.FindAll(".experiment-conditions"));
        Assert.IsEmpty(page.FindAll(".experiment-gap"));
        Assert.AreSequenceEqual(["experiment 7"], context.Api.Calls);
    }

    /// <summary>The keyboard presses a button, and a screen reader hears the order.</summary>
    [TestMethod]
    public async Task OrderIsChosenWithTheHeadersAndStaysAfterARead()
    {
        await using var context = CreateContext();
        var page = Render(context);
        Assert.AreEqual("ascending", GetSort("Variant"));

        GetHeader(page, "Plus: reward for the exit").Click();
        Assert.AreSequenceEqual(["1", "2.5", "5", "10"], page.GetRows(Table).Select(row => row[1]));
        GetHeader(page, "Plus: reward for the exit").Click();
        Assert.AreSequenceEqual(["10", "5", "2.5", "1"], page.GetRows(Table).Select(row => row[1]));
        Assert.AreEqual(("descending", "none"), (GetSort("Plus: reward for the exit"), GetSort("Variant")));

        saved = saved! with { TimeLeft = new ExperimentTimeLeftDto(null) };
        await context.AdvanceAsync(page, 5);

        page.WaitForAssertion(() => Assert.Contains("not known yet", page.Find(".experiment-time-left").TextContent));
        Assert.AreSequenceEqual(["10", "5", "2.5", "1"], page.GetRows(Table).Select(row => row[1]));

        string? GetSort(string label) => GetHeader(page, label).Closest("th")!.GetAttribute("aria-sort");
    }

    [TestMethod]
    public async Task BestIsMarkedInWords()
    {
        saved = Create(
            ExperimentData.Training(11, TrainingStates.Completed, 3, 0.7), ExperimentData.Training(12, TrainingStates.Completed, 3, 0.8));
        await using var context = CreateContext();
        var page = Render(context);

        Assert.AreSequenceEqual(["70.0%", "80.0% (best)"], page.GetRows(Table).Select(row => row[3]));
        Assert.HasCount(1, page.FindAll($"{Table} .experiment-best"));
    }

    [TestMethod]
    public async Task GapAndDifferentConditionsAreNamed()
    {
        saved = ExperimentData.Create(
            [VaryingSettings.ActorSpeed],
            [
                (1, ExperimentData.Training(11, TrainingStates.Completed, 3, 0.7) with { ActorSpeed = 1 }),
                (3, ExperimentData.Training(13, TrainingStates.Completed, 3, 0.7)),
            ],
            3);
        await using var context = CreateContext();
        var page = Render(context);

        Assert.AreEqual("Variant 2 was deleted.", page.Find(".experiment-gap").TextContent.Trim());
        Assert.Contains("different conditions", page.Find(".experiment-conditions").TextContent);
        Assert.Contains("Hero speed", page.Find(".experiment-conditions").TextContent);
    }

    /// <summary>AC-29: also between two variants it is read, and not any more after the last one has ended.</summary>
    [TestMethod]
    public async Task PageIsReadUntilTheLastVariantHasEnded()
    {
        await using var context = CreateContext();
        saved = saved! with { Status = saved.Status with { State = "Running" }, TimeLeft = null };
        var page = Render(context);
        Assert.IsEmpty(page.FindAll(".experiment-time-left"));
        Assert.AreEqual("Running, 2 of 4 ended, 1 failed", page.Find(".experiment-summary").TextContent.Trim());
        await context.AdvanceAsync(page, 5);

        saved = Create([.. Enumerable.Range(11, 4).Select(id => ExperimentData.Training(id, TrainingStates.Completed, 3, 0.9))]);
        await context.AdvanceAsync(page, 5);

        page.WaitForAssertion(() => Assert.StartsWith("Ended, 4 of 4 ended", page.Find(".experiment-summary").TextContent.Trim()));
        Assert.IsFalse(page.HasButton(Stop));
        await context.AdvanceAsync(page, 30);
        Assert.HasCount(3, context.Api.Calls);
    }

    [TestMethod]
    public async Task LastDataStayAfterAnErrorAndADeletedExperimentIsGone()
    {
        await using var context = CreateContext();
        var page = Render(context);
        var read = context.Api.Experiment;
        context.Api.Experiment = (_, _) => throw TestData.NotReady();
        await context.AdvanceAsync(page, 15);
        Assert.HasCount(4, page.GetRows(Table));
        Assert.DoesNotContain("does not exist", page.Markup);

        (context.Api.Experiment, saved) = (read, null);
        await context.AdvanceAsync(page, 15);

        page.WaitForAssertion(() => Assert.Contains("Experiment 7 does not exist, or no longer.", page.Markup));

        // Only what the bar says itself.
        Assert.AreEqual("Server or database unavailable, retrying...", context.History.Entries.Single().Text);
        Assert.IsFalse(page.HasButton(Delete));
    }

    [TestMethod]
    public async Task OtherAddressShowsTheOtherExperimentAndDropsTheAnswerOfTheFirst()
    {
        await using var context = CreateContext();
        var first = new TaskCompletionSource<ExperimentDto>();
        var other = saved! with { Id = 8, Name = "Other" };
        context.Api.Experiment = (id, _) => id == 7 ? first.Task : Task.FromResult(other);
        var page = Render(context);

        page.Render(parameters => parameters.Add(layout => layout.Body, builder =>
        {
            builder.OpenComponent<ExperimentPage>(0);
            builder.AddComponentParameter(1, nameof(ExperimentPage.Id), 8L);
            builder.CloseComponent();
        }));
        await page.InvokeAsync(() => first.SetResult(saved!));

        page.WaitForAssertion(() => Assert.AreEqual("Other", page.Find("h1").TextContent));
    }

    /// <summary>AC-29: the late end of a command changes nothing at the experiment that is shown now.</summary>
    [TestMethod]
    [DataRow(Stop)]
    [DataRow(Delete)]
    public async Task CommandOfAnotherExperimentDoesNotTouchThisOne(string command)
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource();
        context.Api.ExperimentCommand = _ => answer.Task;
        var page = Render(context);
        page.Click(command);
        page.WaitForElement(".mud-dialog");
        page.ClickDialog(command);
        page.WaitForAssertion(() => Assert.IsTrue(page.GetButton(Delete).IsDisabled()));
        var address = context.Services.GetRequiredService<NavigationManager>().Uri;

        saved = saved! with { Id = 8, Name = "Other" };
        page.Render(parameters => parameters.Add(layout => layout.Body, builder =>
        {
            builder.OpenComponent<ExperimentPage>(0);
            builder.AddComponentParameter(1, nameof(ExperimentPage.Id), 8L);
            builder.CloseComponent();
        }));
        page.WaitForAssertion(() => Assert.AreEqual("Other", page.Find("h1").TextContent));
        Assert.IsFalse(page.GetButton(Delete).IsDisabled());
        await page.InvokeAsync(answer.SetResult);

        page.WaitForAssertion(() => Assert.Contains("Experiment Exits is", page.Find(".mud-snackbar").TextContent));
        Assert.AreEqual(address, context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.AreEqual("Other", page.Find("h1").TextContent);
        Assert.HasCount(4, page.GetRows(Table));
    }

    /// <summary>AC-16 and AC-29: an answer from before the command comes after it.</summary>
    [TestMethod]
    public async Task StopKeepsWhatHasEndedAndDropsAnOldAnswer()
    {
        await using var context = CreateContext();
        var page = Render(context);
        var (before, old) = (saved!, new TaskCompletionSource<ExperimentDto>());
        var read = context.Api.Experiment;
        context.Api.Experiment = (_, _) => old.Task;
        await context.AdvanceAsync(page, 5);
        context.Api.Experiment = read;
        context.Api.ExperimentCommand = _ =>
        {
            saved = ExperimentData.Create(
                [VaryingSettings.ExitReward], [.. before.Variants.Take(2).Select(item => (item.Variant, item.Training))], 4);
            return Task.CompletedTask;
        };

        page.Click(Stop);
        var question = page.WaitForElement(".mud-dialog").TextContent;
        Assert.Contains("Variants 3 and 4 wait or run", question);
        Assert.Contains("Variants 1 and 2 have ended and are kept", question);
        page.ClickDialog(Stop);
        page.WaitForAssertion(() => Assert.Contains("stop experiment 7", context.Api.Calls));
        await page.InvokeAsync(() => old.SetResult(before));

        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(Table)));
        Assert.StartsWith("Ended, 2 of 2 ended, 1 failed, 2 deleted", page.Find(".experiment-summary").TextContent.Trim());
        Assert.AreEqual("Variants 3 and 4 were deleted.", page.Find(".experiment-gap").TextContent.Trim());
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "stop experiment 7"));
        Assert.IsFalse(page.HasButton(Stop));
        Assert.IsFalse(page.GetButton(Delete).IsDisabled());
    }

    /// <summary>Nothing had ended, so the experiment is gone. That is no error.</summary>
    [TestMethod]
    public async Task StopThatLeavesNothingSaysSo()
    {
        saved = Create(ExperimentData.Training(11, TrainingStates.Running), ExperimentData.Training(12, TrainingStates.Queued));
        await using var context = CreateContext();
        context.Api.ExperimentCommand = _ =>
        {
            saved = null;
            return Task.CompletedTask;
        };
        var page = Render(context);

        page.Click(Stop);
        Assert.Contains("nothing would be left", page.WaitForElement(".mud-dialog").TextContent);
        page.ClickDialog(Stop);

        page.WaitForAssertion(() => Assert.Contains("No variant had ended, so nothing of it is left.", page.Markup));
        Assert.IsEmpty(context.History.Entries);
        Assert.IsFalse(page.HasButton(Delete));
    }

    [TestMethod]
    [DataRow(Stop)]
    [DataRow(Delete)]
    public async Task NothingIsSentWithoutTheConfirmation(string command)
    {
        await using var context = CreateContext();
        var page = Render(context);

        page.Click(command);
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreSequenceEqual(["experiment 7"], context.Api.Calls);
    }

    [TestMethod]
    public async Task DeleteGoesToTheList()
    {
        await using var context = CreateContext();
        var page = Render(context);

        page.Click(Delete);
        Assert.Contains("with all its 4 trainings, their data and models", page.WaitForElement(".mud-dialog").TextContent);
        page.ClickDialog(Delete);

        page.WaitForAssertion(() => Assert.EndsWith(
            Routes.Experiments, context.Services.GetRequiredService<NavigationManager>().Uri));
        Assert.Contains("delete experiment 7", context.Api.Calls);
    }

    /// <summary>The result is not known: no button can be pressed until the page has read what is there.</summary>
    [TestMethod]
    [DataRow(Stop, true)]
    [DataRow(Stop, false)]
    [DataRow(Delete, true)]
    [DataRow(Delete, false)]
    public async Task UnknownResultIsReadAgainAndNothingIsSentTwice(string command, bool isGone)
    {
        await using var context = CreateContext();
        var page = Render(context);
        var answer = new TaskCompletionSource<ExperimentDto>();
        context.Api.ExperimentCommand = _ =>
        {
            context.Api.Experiment = (_, _) => answer.Task;
            throw TestData.Lost();
        };

        page.Click(command);
        page.WaitForElement(".mud-dialog");
        page.ClickDialog(command);
        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        page.WaitForAssertion(() => Assert.AreEqual("experiment 7", context.Api.Calls[^1]));
        Assert.IsTrue(page.GetButton(Delete).IsDisabled());
        Assert.HasCount(4, page.GetRows(Table));

        await page.InvokeAsync(() =>
        {
            if (isGone)
            {
                answer.SetException(new ApiException(ErrorCodes.ExperimentNotFound, 404));
            }
            else
            {
                answer.SetResult(saved!);
            }
        });

        page.WaitForAssertion(() => Assert.AreEqual(
            isGone, page.Markup.Contains("Experiment 7 does not exist", StringComparison.Ordinal)));
        page.WaitForAssertion(() => Assert.AreEqual(!isGone, page.HasButton(Delete) && !page.GetButton(Delete).IsDisabled()));
        Assert.HasCount(1, context.Api.Calls.Where(call => call.EndsWith(" experiment 7", StringComparison.Ordinal)));
    }

    /// <summary>AC-17: refused with everything that uses the models, or only the running one is left.</summary>
    [TestMethod]
    [DataRow(ErrorCodes.ExperimentInUse, 4)]
    [DataRow(ErrorCodes.ExperimentPartlyDeleted, 1)]
    public async Task DeleteThatLeavesSomethingNamesTheUsers(string code, int left)
    {
        await using var context = CreateContext();
        context.Api.ExperimentCommand = _ =>
        {
            saved = ExperimentData.Create(
                [VaryingSettings.ExitReward], [.. saved!.Variants.Take(left).Select(item => (item.Variant, item.Training))], 4);
            throw new ApiException(code, 409)
            {
                Variants = [new VariantInUseDto(11, 1, "Exits v1", [3, 5], ["Large"], [])],
            };
        };
        var page = Render(context);

        page.Click(Delete);
        page.WaitForElement(".mud-dialog");
        page.ClickDialog(Delete);

        page.WaitForAssertion(() => Assert.HasCount(left, page.GetRows(Table)));
        var entry = context.History.Entries.Single();
        Assert.AreEqual(code, entry.Code);
        Assert.EndsWith("Exits v1 is used by: series 3, 5; preset Large.", entry.Text);
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton(Delete).IsDisabled()));
    }

    /// <summary>AC-23: in the order of the variants, whatever the table is sorted by.</summary>
    [TestMethod]
    public async Task ShowChartsOpensTheVariantsWithPoints()
    {
        await using var context = CreateContext();
        var page = Render(context);
        GetHeader(page, "Variant").Click();
        Assert.StartsWith("4:", page.GetRows(Table)[0][0]);

        page.Click("Show charts");

        Assert.EndsWith("/charts?training=11&training=13", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [TestMethod]
    [DataRow(TrainingStates.Running, "no data yet")]
    [DataRow(TrainingStates.Failed, "no data recorded")]
    public async Task ShowChartsSaysWhyItIsDisabled(string state, string reason)
    {
        saved = Create(ExperimentData.Training(11, state), ExperimentData.Training(12, TrainingStates.Failed));
        await using var context = CreateContext();
        var page = Render(context);

        var button = page.GetButton("Show charts");
        Assert.IsTrue(button.IsDisabled());
        Assert.AreEqual(reason, button.ParentElement!.GetAttribute("title"));
    }

    [TestMethod]
    public async Task StartSimilarOpensTheForm()
    {
        await using var context = CreateContext();
        var page = Render(context);

        page.Click("Start similar");

        Assert.EndsWith("/trainings/start?likeExperiment=7", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    private static ExperimentDto Create(params TrainingDto[] trainings) => ExperimentData.Create(
        [VaryingSettings.ExitReward], [.. trainings.Select((training, index) => (index + 1, training))]);

    private static IElement GetHeader(IRenderedComponent<MainLayout> page, string label) =>
        page.FindAll($"{Table} thead button").Single(button => button.TextContent.Trim() == label);

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Experiment = (_, _) =>
            saved is null ? throw new ApiException(ErrorCodes.ExperimentNotFound, 404) : Task.FromResult(saved);
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context) =>
        context.RenderPage<ExperimentPage>((nameof(ExperimentPage.Id), 7L));
}
