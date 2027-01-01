using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>AC-21 of spec 0013, the page of a training.</summary>
[TestClass]
public sealed class TrainingPageTests
{
    private const string Stages = ".training-stages";
    private const string Html = "<script>alert('x')</script><b id=\"evil\">bold</b>\nsecond line";

    private static readonly string[] StageTexts = ["1. 20x20", "2. 20x20", "3. 50x10", "before the first one"];

    private TrainingDto? training;

    [TestMethod]
    public async Task RunningTrainingShowsWhereItIs()
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Running,
            TestData.CreateStage(1, TrainingStageStates.Reached, 10_412, 0.998),
            TestData.CreateStage(2, TrainingStageStates.Running, 4_100, 0.71),
            TestData.CreateStage(3)) with { TimeLeft = new TimeLeftDto("Known", 720, 5100, 34, 3, 0.438) });

        var page = Render(context);

        Assert.Contains("the model learns in stage 2. 20x20 now. The training has 3 stages. ", GetSummary(page));
        var timeLeft = page.Find(".training-summary [tabindex='0']");
        Assert.AreEqual("Time left for the whole training: roughly 1 h 25 min.", timeLeft.TextContent);
        Assert.StartsWith("Calculated from the latest 34 episodes and 3 learnings", page.GetExplanation(timeLeft));
        var heads = page.FindAll($"{Stages} thead [tabindex='0']");
        Assert.AreSequenceEqual(["Time per episode", "Time left"], heads.Select(head => head.TextContent));
        Assert.Contains("up to about n times", page.GetExplanation(heads[0]));
        Assert.StartsWith("Calculated from the latest 34 episodes", page.GetExplanation(heads[1]));
        Assert.Contains("250 ms", page.Markup);
        Assert.Contains("The number of episodes is a minimum: the last rollout is played to its end.", page.Markup);
        var rows = page.GetRows(Stages);
        Assert.AreSequenceEqual(["1. 10x10", "10,412 / 10,000", "99.8%", "12.5%", "12.3", "1 min 0 s", "12.5 ms", "—", "reached"], rows[0]);
        Assert.AreSequenceEqual(["2. 20x20", "4,100 / 10,000", "71.0%", "12.5%", "12.3", "1 min 0 s", "12.5 ms", "about 12 min", "running"], rows[1]);
        Assert.AreSequenceEqual(["3. 30x30", "0 / 10,000", "—", "—", "—", "1 min 0 s", "—", "roughly 1 h 15 min", "waiting"], rows[2]);
        Assert.AreSequenceEqual(
            ["100", "41", "0"], page.FindAll("[role=progressbar]").Select(bar => bar.GetAttribute("aria-valuenow")));
        Assert.StartsWith("2. 20x20", page.Find("[aria-current=step]").TextContent.Trim());
        AssertButtons(page, hasModel: false);
    }

    /// <summary>Spec 0014, requirement 20.</summary>
    [TestMethod]
    public async Task TrainingOfTheHeroWithEnemiesShowsAllItsSettingsAndEnds()
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.Reached, 3_000, 0.9),
            TestData.CreateStage(2, TrainingStageStates.NotReached, 10_000, 0.2) with
            {
                WithEnemies = true, ThresholdPercent = 41, CaughtRate = 0.7, TurnLimitRate = 0.1, StepsPerGame = null,
            }) with
            {
                Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: 1_234, HasUsableModel: true, SeesEnemies: true)],
                Enemies = new EnemiesDto
                {
                    Way = "FixedNumber", Value = null, Count = 3,
                    Distance = 7, Speed = 4, VisionRadius = 9, Brain = "TrainedModel", ModelId = 8, ModelName = "Hunter",
                    ModelDeleted = true,
                },
                ExitReward = 2.25m,
                CaughtPenalty = -3.5m,
                Penalty = -0.75m,
                WallPenalty = -0.0005m,
                ThresholdPercent = 41,
            });

        var page = Render(context);

        Assert.AreSequenceEqual(
            ["2. 20x20", "10,000 / 10,000", "20.0%", "70.0%", "10.0%", "12.5%", "—", "—", "—", "12.3", "1 min 0 s", "12.5 ms", "—", "not reached", "Run Start series"],
            page.GetRows(Stages)[1]);
        Assert.StartsWith("1. 10x10", page.GetRows(Stages)[0][0]);
        Assert.EndsWith("without enemies", page.GetRows(Stages)[0][0]);
        Assert.HasCount(1, page.FindAll("[aria-label='Below the threshold of 41%']"));
        Assert.DoesNotContain("the last rollout is played to its end", page.Markup);
        foreach (var text in new[]
        {
            "Hunter", "(deleted)", "3 enemies", "distance at least 7", "speed 4", "1,234", "2.25", "-3.5", "-0.75", "-0.0005", "41% of found exits",
            "Penalty for each hit into a wall",
        })
        {
            Assert.Contains(text, page.Markup, text);
        }

        AssertButtons(page, hasModel: true);
    }

    [TestMethod]
    public async Task TrainingOfTheEnemiesShowsTheirRewardsAndOffersTheirModel()
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.NotReached, 30_000, 0.8) with
            {
                WithEnemies = true, ThresholdPercent = 42, StepsPerGame = null,
            }) with
            {
                Learns = "Enemies",
                Sides = [new TrainingSideDto(ActorSides.Enemy, Learnings: 77, HasUsableModel: true, SeesEnemies: true)],
                Brain = "TrainedModel",
                ModelId = 9,
                ModelName = "Runner",
                Enemies = TestData.NoEnemies with { Count = 2, Brain = null },
                ExitReward = null,
                Penalty = null,
                WallPenalty = null,
                EnemyRewards = new EnemyRewardsDto { CatchReward = 1.5m, CatchBonus = 0.35m, ExitPenalty = -2.5m, Penalty = -0.45m, WallPenalty = -0.005m },
                ThresholdPercent = 42,
                ThresholdNotReached = true,
            });

        var page = Render(context);

        Assert.Contains("fewer than 42% catches", GetSummary(page));
        foreach (var text in new[] { "Runner", "2 enemies", "77", "1.5", "0.35", "-2.5", "-0.45", "-0.005", "42% of catches" })
        {
            Assert.Contains(text, page.Markup, text);
        }

        Assert.DoesNotContain("Penalty for each hit into a wall", page.Markup);

        AssertStagesToRun(page, last: 1, finished: 1);
    }

    /// <summary>Spec 0014, requirements 19 and 20. Only a side that has learned has a model.</summary>
    [TestMethod]
    [DataRow("BothInTurns", 7, true)]
    [DataRow("BothInTurns", 7, false)]
    [DataRow("BothAtOnce", null, true)]
    [DataRow("BothAtOnce", null, false)]
    public async Task JointTrainingShowsBothSidesAndOffersTheirModels(string mode, int? learningsPerPhase, bool haveEnemiesLearned)
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.Finished, 10_003, 0.59) with
            {
                WithEnemies = true, ThresholdPercent = null, CaughtRate = 0.31, TurnLimitRate = 0.1, StepsPerGame = null,
                GamesWithFewerEnemies = 0,
            }) with
            {
                Learns = mode,
                LearningsPerPhase = learningsPerPhase,
                Sides =
                [
                    new TrainingSideDto(ActorSides.Hero, Learnings: 1_234, HasUsableModel: true, SeesEnemies: true),
                    new TrainingSideDto(
                        ActorSides.Enemy, haveEnemiesLearned ? 1_111 : 0, HasUsableModel: haveEnemiesLearned, SeesEnemies: true),
                ],
                Enemies = TestData.NoEnemies with { Count = 2, Brain = null },
                CaughtPenalty = -3.5m,
                EnemyRewards = TestData.EnemyRewards,
                ThresholdPercent = null,
            });

        var page = Render(context);

        Assert.AreEqual("Completed: all stages are done.", GetSummary(page));
        Assert.AreSequenceEqual(
            ["1. 10x10", "10,003 / 10,000", "59.0%", "31.0%", "10.0%", "12.5%", "—", "—", "0 of 10,003 games", "12.3", "1 min 0 s", "12.5 ms", "—", "finished", "Run Start series"],
            page.GetRows(Stages)[0]);
        Assert.IsEmpty(page.FindAll("[aria-label^='Below the threshold']"));
        Assert.DoesNotContain("Threshold", page.Markup);
        foreach (var text in new[]
        {
            NameTexts.GetMode(mode), "Learnings of the hero", "1,234", "Learnings of the enemies", "-3.5",
            "Reward of every enemy for a catch", haveEnemiesLearned ? "1,111" : "2 enemies",
            "Penalty for each hit into a wall", "Penalty of an enemy for each hit into a wall",
        })
        {
            Assert.Contains(text, page.Markup, text);
        }

        Assert.AreEqual(learningsPerPhase is not null, page.Markup.Contains("7, the hero begins", StringComparison.Ordinal));
        Assert.AreEqual(learningsPerPhase is not null, page.Markup.Contains("per phase", StringComparison.Ordinal));
        // One button with both models, also when one of them is missing.
        AssertStagesToRun(page, last: 1, finished: 1);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ModelThatDoesNotSeeEnemiesIsMarked(bool sees)
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Completed) with
        {
            Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: 5, HasUsableModel: true, SeesEnemies: sees)],
        });

        Assert.AreEqual(!sees, Render(context).Markup.Contains("does not see enemies", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task QueuedTrainingShowsWhatItWaitsFor()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Queued) with
        {
            Queue = new QueuePlaceDto(2, new QueueHolderDto(QueueHolderDto.Series, 16, null, SeriesStates.Interrupted)),
        });

        var page = Render(context);

        Assert.StartsWith("Queued", GetSummary(page));
        Assert.Contains("Waiting for series 16: it is interrupted", page.Markup);
        Assert.Contains("2 before it in the queue", page.Markup);
        AssertButtons(page, hasModel: false);
    }

    [TestMethod]
    [DataRow(false, "Completed: all stages are done.")]
    [DataRow(true, "Completed early, threshold not reached")]
    public async Task CompletedTrainingSaysHowItEndedAndIsNotReadAgain(bool isEarly, string expected)
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.NotReached, 10_000, 0.5),
            TestData.CreateStage(2, TrainingStageStates.NotReached, 10_000, 0.4),
            TestData.CreateStage(3)) with
            {
                ThresholdNotReached = isEarly,
                Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: 12, HasUsableModel: true, SeesEnemies: false)],
                HasUsableModel = true,
            });

        var page = Render(context);

        Assert.StartsWith(expected, GetSummary(page));
        Assert.HasCount(2, page.FindAll("[aria-label='Below the threshold of 80%']"));
        Assert.AreEqual("not reached", page.GetRows(Stages)[0][^2]);
        Assert.IsEmpty(page.FindAll("[aria-current=step]"));
        AssertButtons(page, hasModel: true);
        AssertStagesToRun(page, last: 2, finished: 2);
        await context.AdvanceAsync(page, 30);
        Assert.AreEqual(1, CountReads(context));
    }

    [TestMethod]
    public async Task FailedTrainingShowsItsErrorAndTheTextOfTheTrainerAsText()
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Failed,
            TestData.CreateStage(1, TrainingStageStates.Reached, 10_412, 0.998),
            TestData.CreateStage(2, TrainingStageStates.Running, 4_100, 0.71),
            TestData.CreateStage(3)) with
            {
                Failure = new TrainingFailureDto(
                    "TrainerFailed", TestData.Now, 2, 4_100, "0af7651916cd43dd8448eb211c80319c", Html),
                Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: 12, HasUsableModel: true, SeesEnemies: false)],
                HasUsableModel = true,
            });

        var page = Render(context);

        Assert.AreEqual("Failed.", GetSummary(page));
        Assert.AreEqual("failed", page.GetRows(Stages)[1][^2]);
        Assert.Contains("The trainer reported an error", page.Markup);
        Assert.Contains("2. 20x20", page.Markup);
        Assert.Contains("0af7651916cd43dd8448eb211c80319c", page.Markup);
        Assert.AreEqual(Html, page.Find(".trainer-text").TextContent);
        Assert.IsEmpty(page.FindAll("#evil"));
        Assert.IsEmpty(page.FindAll("script"));
        Assert.IsEmpty(context.History.Entries);
        Assert.IsEmpty(page.FindComponents<NotificationMessage>());
        AssertButtons(page, hasModel: true);
    }

    /// <summary>
    /// Spec 0021, AC-55 with enemies, whose table has more columns: both times are under their heads. When the training has failed, the
    /// stage that is still Running has a dash too, and nothing on the page is a time left.
    /// </summary>
    [TestMethod]
    [DataRow(TrainingStates.Running, "about 12 min", "roughly 3 min", "Time left for the whole training: roughly 15 min.")]
    [DataRow(TrainingStates.Failed, "—", "—", null)]
    public async Task TimesAreUnderTheirHeadsWithEnemies(string state, string running, string waiting, string? heading)
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            state,
            TestData.CreateStage(1, TrainingStageStates.Running, 4_100, 0.71) with { WithEnemies = true },
            TestData.CreateStage(2) with { WithEnemies = true, EpisodesToPlay = 300 }) with
            {
                TimeLeft = state == TrainingStates.Running ? new TimeLeftDto("Known", 720, 870, 34, 3, 0.5) : null,
            });

        var page = Render(context);

        var heads = page.FindAll($"{Stages} thead th").Select(GetVisible).ToList();
        var first = heads.IndexOf("Running time");
        Assert.AreSequenceEqual(["Running time", "Time per episode", "Time left"], heads.Skip(first).Take(3));
        var rows = page.GetRows(Stages);
        Assert.AreSequenceEqual(["1 min 0 s", "12.5 ms", running], rows[0].Skip(first).Take(3));
        Assert.AreSequenceEqual(["1 min 0 s", "—", waiting], rows[1].Skip(first).Take(3));
        Assert.AreEqual(heading is not null, GetSummary(page).EndsWith(heading ?? "Time left", StringComparison.Ordinal));
        Assert.AreEqual(heading is null ? 0 : 1, page.FindAll("*").Count(
            item => item.Children.Length == 0 && item.TextContent.StartsWith("Time left for", StringComparison.Ordinal)));
        Assert.DoesNotContain("played to its end", page.Markup);

        var labels = page.FindAll(".mud-typography-caption").Select(GetVisible).ToList();
        Assert.AreEqual("Average time per episode", labels[labels.IndexOf("Running time") + 1]);

        // Without the explanation for screen readers.
        static string GetVisible(IElement item) => (item.QuerySelector("[tabindex='0']") ?? item).TextContent.Trim();
    }

    /// <summary>Spec 0023, requirement 9: the two dashes say why, and no data is never 0.</summary>
    [TestMethod]
    public async Task GamesWithFewerEnemiesAndTypedNumbersAreShown()
    {
        var played = TestData.CreateStage(1, TrainingStageStates.Finished, 4_000, 0.5) with { WithEnemies = true, EnemyCount = 9 };
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.Finished, 3_000, 0.9),
            played with { Number = 2, EnemyCount = 10, IsEnemyCountTyped = true, GamesWithFewerEnemies = 12 },
            played with { Number = 3, GamesWithFewerEnemies = 0 },
            played with { Number = 4, GamesWithFewerEnemies = null },
            played with { Number = 5, State = TrainingStageStates.Waiting, Episodes = 0, GamesWithFewerEnemies = 0 }) with
            {
                Enemies = TestData.NoEnemies with { Count = 9 },
            });

        var page = Render(context);

        Assert.AreSequenceEqual(
            ["—", "12 of 4,000 games", "0 of 4,000 games", "—", "no games yet"], page.GetRows(Stages).Select(row => row[8]));
        Assert.IsNotNull(page.FindAll($"{Stages} tbody tr")[3].Children[8].QuerySelector($"[aria-label='{CollisionTexts.NotRecorded}']"));
        Assert.IsNotNull(page.FindAll($"{Stages} tbody tr")[0].Children[8].QuerySelector($"[aria-label='{CollisionTexts.NoEnemies}']"));
        var settings = page.FindAll("table").Single(table => table.TextContent.Contains("Games at the same time", StringComparison.Ordinal));
        Assert.AreSequenceEqual(
            ["0", "10 (typed)", "9", "9", "9"],
            settings.QuerySelectorAll("tbody tr").Select(row => row.Children[3].TextContent.Trim()));
    }

    /// <summary>AC-10 of spec 0015: the number tells two stages of one size apart.</summary>
    [TestMethod]
    [DataRow(1, "1. 20x20")]
    [DataRow(2, "2. 20x20")]
    [DataRow(3, "3. 50x10")]
    [DataRow(null, "before the first one")]
    public async Task StagesAndTheErrorAreNamedByNumberAndSize(int? failed, string expected)
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3,
            TrainingStates.Failed,
            [
                .. new[] { (20, 20), (20, 20), (50, 10) }.Select((size, index) => TestData.CreateStage(index + 1) with
                {
                    Width = size.Item1, Height = size.Item2,
                }),
            ]) with
            {
                Failure = new TrainingFailureDto("TrainerFailed", TestData.Now, failed, failed is null ? null : 5, null, null),
            });

        var page = Render(context);

        Assert.AreSequenceEqual(["1. 20x20", "2. 20x20", "3. 50x10"], page.GetRows(Stages).Select(row => row[0]));
        var error = page.FindComponent<UI.Web.Features.Training.Details.TrainingFailure>().Markup;
        Assert.AreSequenceEqual(
            [expected], StageTexts.Where(text => error.Contains(text, StringComparison.Ordinal)));
        Assert.AreEqual(failed is 1 or 2, error.Contains("20x20", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("TrainerNotAvailable", "docker compose up -d --wait")]
    [DataRow("Interrupted", "Host or the database went down")]
    [DataRow("EngineFailed", "Host failed while it played")]
    public async Task EveryFailureIsSaidInWords(string code, string expected)
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Failed) with
        {
            Failure = new TrainingFailureDto(code, TestData.Now, null, null, null, null),
        });

        var page = Render(context);

        Assert.Contains(expected, page.Markup);
        Assert.Contains("before the first one", page.Markup);
        Assert.IsEmpty(page.FindAll(".trainer-text"));
        AssertButtons(page, hasModel: false);
    }

    [TestMethod]
    public async Task RunningTrainingIsReadUntilItHasEnded()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running));
        var page = Render(context);

        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual(2, CountReads(context)));
        training = TestData.CreateTraining(3, TrainingStates.Completed);
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.StartsWith("Completed", GetSummary(page)));

        await context.AdvanceAsync(page, 30);
        Assert.AreEqual(3, CountReads(context));
    }

    [TestMethod]
    public async Task LeavingThePageEndsItsReads()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running));
        var page = Render(context);

        page.Render(parameters => parameters.Add(layout => layout.Body, _ => { }));
        await context.AdvanceAsync(page, 30);

        Assert.AreEqual(1, CountReads(context));
    }

    [TestMethod]
    public async Task OtherAddressShowsTheOtherTrainingAndDropsTheAnswerOfTheFirst()
    {
        await using var context = CreateContext(null);
        var first = new TaskCompletionSource<TrainingDto>();
        context.Api.Training = (id, _) =>
            id == 3 ? first.Task : Task.FromResult(TestData.CreateTraining(id, TrainingStates.Completed));
        var page = Render(context);

        page.Render(parameters => parameters.Add(layout => layout.Body, builder =>
        {
            builder.OpenComponent<TrainingPage>(0);
            builder.AddComponentParameter(1, nameof(TrainingPage.Id), 4L);
            builder.CloseComponent();
        }));
        await page.InvokeAsync(() => first.SetResult(TestData.CreateTraining(3, TrainingStates.Running)));

        page.WaitForAssertion(() => Assert.AreEqual("PPO 30x30 b20 r5 #4", page.Find("h1").TextContent));
        Assert.StartsWith("Completed", GetSummary(page));
    }

    [TestMethod]
    public async Task AnswerFromBeforeARenameIsDropped()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running));
        var page = Render(context);
        var old = new TaskCompletionSource<TrainingDto>();
        context.Api.Training = (_, _) => old.Task;
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.AreEqual(2, CountReads(context)));

        page.Click("Rename");
        page.WaitForElement(".mud-dialog");
        Assert.AreEqual("PPO 30x30 b20 r5 #3", page.Find(".mud-dialog input").GetAttribute("value"));
        await page.Find(".mud-dialog input").ChangeAsync("New name");
        context.Api.Training = (_, _) => Task.FromResult(
            TestData.CreateTraining(3, TrainingStates.Running) with { Name = "New name" });
        page.ClickDialog("Rename");
        page.WaitForAssertion(() => Assert.Contains("rename training 3 New name", context.Api.Calls));
        await page.InvokeAsync(() => old.SetResult(TestData.CreateTraining(3, TrainingStates.Queued)));

        page.WaitForAssertion(() => Assert.AreEqual("New name", page.Find("h1").TextContent));
        Assert.StartsWith("Running", GetSummary(page));
    }

    [TestMethod]
    public async Task TakenNameIsShownInTheDialog()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Completed));
        context.Api.TrainingCommand = _ => throw new ApiException(ErrorCodes.TrainingNameTaken, 409);
        var page = Render(context);

        page.Click("Rename");
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Rename");

        page.WaitForAssertion(() => Assert.Contains(
            ErrorTexts.Get(ErrorCodes.TrainingNameTaken), page.Find(".mud-dialog").TextContent));
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelIsSentOnlyAfterTheConfirmation(bool isConfirmed)
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running));
        var page = Render(context);

        page.Click("Cancel");
        Assert.Contains("cannot be undone", page.WaitForElement(".mud-dialog").TextContent);
        page.ClickDialog(isConfirmed ? "Cancel training" : "Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        page.WaitForAssertion(() => Assert.AreEqual(isConfirmed, context.Api.Calls.Contains("cancel training 3")));
        page.WaitForAssertion(() => Assert.AreEqual(
            isConfirmed, context.Services.GetRequiredService<NavigationManager>().Uri.EndsWith(
                Routes.Trainings, StringComparison.Ordinal)));
    }

    /// <summary>The page reads again, so it shows whether the training is still there.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelWithoutAnAnswerShowsWhatIsThere(bool isDeleted)
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Completed));
        context.Api.TrainingCommand = _ =>
        {
            training = isDeleted ? null : training;
            throw TestData.Lost();
        };
        var page = Render(context);

        page.Click("Cancel");
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Cancel training");

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        page.WaitForAssertion(() => Assert.AreEqual(isDeleted, page.Markup.Contains("Training 3 does not exist", StringComparison.Ordinal)));
        page.WaitForAssertion(() => Assert.AreEqual(!isDeleted, page.HasButton("Cancel") && !page.GetButton("Cancel").IsDisabled()));
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "cancel training 3"));
    }

    [TestMethod]
    public async Task WhatTheTrainerReportedIsShown()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running) with
        {
            LearningParameters = new Dictionary<string, string> { ["batch_size"] = "256" },
            Versions = new Dictionary<string, string> { ["torch"] = "2.16.0" },
        });

        var page = Render(context);

        foreach (var text in new[] { "batch_size", "256", "torch", "2.16.0" })
        {
            Assert.Contains(text, page.Markup);
        }
    }

    [TestMethod]
    public async Task RefusedCancelNamesWhatUsesTheModel()
    {
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Completed));
        context.Api.TrainingCommand = _ => throw new ApiException(ErrorCodes.ModelInUse, 409)
        {
            SeriesIds = [16, 17],
            PresetNames = ["Mine"],
        };
        var page = Render(context);

        page.Click("Cancel");
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Cancel training");

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        Assert.EndsWith("Used by: series 16, 17; preset Mine.", context.History.Entries.Single().Text);
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Cancel").IsDisabled()));
    }

    /// <summary>AC-38 of spec 0021. A stage that failed or still waits is no finished one.</summary>
    [TestMethod]
    [DataRow(TrainingStageStates.Reached, true, 1)]
    [DataRow(TrainingStageStates.Reached, false, 0)]
    [DataRow(TrainingStageStates.Running, false, 0)]
    public async Task FailedTrainingRunsItsLastFinishedStageOrSaysWhyNot(string first, bool hasModel, int finished)
    {
        await using var context = CreateContext(TestData.CreateTraining(
            3, TrainingStates.Failed, TestData.CreateStage(1, first, 10_000, 0.9), TestData.CreateStage(2, TrainingStageStates.Running)) with
            {
                Sides = [new TrainingSideDto(ActorSides.Hero, Learnings: hasModel ? 3 : 0, hasModel, SeesEnemies: false)],
            });

        var page = Render(context);

        AssertStagesToRun(page, last: 1, finished);
        Assert.AreEqual(
            !hasModel && first == TrainingStageStates.Reached,
            page.Markup.Contains("ended without any learning", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(TrainingStates.Queued)]
    [DataRow(TrainingStates.Completed)]
    public async Task StartSimilarOpensTheFormAndSendsNothing(string state)
    {
        await using var context = CreateContext(TestData.CreateTraining(3, state));
        var page = Render(context);

        page.Click("Start similar");

        Assert.EndsWith("/trainings/start?like=3", context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.AreSequenceEqual(["training 3"], context.Api.Calls);
    }

    [TestMethod]
    public async Task TrainingThatDoesNotExistIsSaidOnceAndNotReadAgain()
    {
        await using var context = CreateContext(null);

        var page = Render(context);

        page.WaitForAssertion(() => Assert.Contains("Training 3 does not exist", page.Markup));
        await context.AdvanceAsync(page, 30);
        Assert.AreEqual(1, CountReads(context));
        Assert.IsEmpty(context.History.Entries);
        Assert.IsFalse(page.HasButton("Cancel"));
    }

    /// <summary>Spec 0021, AC-42: the parameters as the trainer reports them today, and one of a later version.</summary>
    [TestMethod]
    public async Task LearningParametersHaveTheirTextsAndAnUnknownOneHasNone()
    {
        string[] known =
        [
            "algorithm", "policy", "net_arch", "activation_fn", "optimizer", "learning_rate", "batch_size", "n_epochs", "gamma",
            "gae_lambda", "clip_range", "clip_range_vf", "normalize_advantage", "ent_coef", "vf_coef", "max_grad_norm", "target_kl",
        ];
        await using var context = CreateContext(TestData.CreateTraining(3, TrainingStates.Running) with
        {
            LearningParameters = known.Append("new_parameter").ToDictionary(name => name, name => $"value of {name}"),
        });

        var page = Render(context);

        var tooltips = page.FindComponents<SettingHelp>().Select(help => help.Instance.Setting).ToDictionary(setting => setting.Label);
        string[] others = ["Time per episode", "Time left", "Average time per episode"];
        Assert.AreSequenceEqual(known.Concat(others).Order(StringComparer.Ordinal), tooltips.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("counts about 37%", tooltips["gamma"].Explanation);
        Assert.AreEqual(tooltips["policy"].Explanation, tooltips["net_arch"].Explanation);
        foreach (var name in known.Append("new_parameter"))
        {
            Assert.Contains($"value of {name}", page.Markup);
        }

        Assert.Contains("new_parameter", page.FindAll("span, p").Select(item => item.TextContent.Trim()));
    }

    private UiTestContext CreateContext(TrainingDto? shown)
    {
        training = shown;
        var context = new UiTestContext();
        context.Api.Training = (_, _) =>
            training is null ? throw new ApiException(ErrorCodes.TrainingNotFound, 404) : Task.FromResult(training);
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context) =>
        context.RenderPage<TrainingPage>((nameof(TrainingPage.Id), 3L));

    private static string GetSummary(IRenderedComponent<MainLayout> page) =>
        page.Find(".training-summary").TextContent.Trim();

    private static int CountReads(UiTestContext context) => context.Api.Calls.Count(call => call == "training 3");

    private static void AssertButtons(IRenderedComponent<MainLayout> page, bool hasModel)
    {
        Assert.IsTrue(page.HasButton("Rename"));
        Assert.IsTrue(page.HasButton("Cancel"));
        Assert.AreEqual(hasModel, page.FindAll("a[href^='/run?']").Count > 0);
        Assert.AreEqual(hasModel, page.FindAll("a[href^='/series/start?']").Count > 0);
    }

    /// <summary>Both buttons for the last finished stage, and both in the row of every finished one.</summary>
    private static void AssertStagesToRun(IRenderedComponent<MainLayout> page, int last, int finished)
    {
        foreach (var form in new[] { "/run", "/series/start" })
        {
            string[] expected = finished == 0 ? [] :
                [$"{form}?training=3&stage={last}", .. Enumerable.Range(1, finished).Select(stage => $"{form}?training=3&stage={stage}")];
            Assert.AreSequenceEqual(expected, page.FindAll($"a[href^='{form}?']").Select(link => link.GetAttribute("href")));
        }
    }
}
