using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0023, requirements 1 to 8: the numbers of the stages and the room for them, without a page.</summary>
[TestClass]
public sealed class TypedEnemiesTests
{
    private readonly FakeApi api = new();
    private readonly TrainingForm form;

    /// <summary>10x10, 20x20 and 30x30 with the rule <em>3 per 10x10 by side</em>.</summary>
    public TypedEnemiesTests()
    {
        form = CreateForm();
        form.SetEnemyValue(3);
    }

    /// <summary>AC-1.</summary>
    [TestMethod]
    public void TypedNumberStaysAndTheOthersFollow()
    {
        form.Stages[1].TypedEnemyCount = 10;
        AssertNumbers(3, 10, 9);
        form.SetEnemyValue(4);
        AssertNumbers(4, 10, 12);
        (form.Stages[1].Width, form.Stages[1].Height) = (40, 40);
        AssertNumbers(4, 10, 12);

        form.Stages[1].TypedEnemyCount = null;
        AssertNumbers(4, 16, 12);
        form.SetEnemyValue(3);
        AssertNumbers(3, 12, 9);
    }

    /// <summary>AC-2.</summary>
    [TestMethod]
    public void TypedNumberBelongsToItsRow()
    {
        form.Stages[2].TypedEnemyCount = 9;
        form.Remove(form.Stages[0]);
        form.SetEnemyValue(4);
        AssertNumbers(8, 9);

        form.AddBelow(form.Stages[1]);
        AssertNumbers(8, 9, 9);
        form.Stages[2].TypedEnemyCount = 5;
        AssertNumbers(8, 9, 5);
    }

    /// <summary>AC-2: without the mark the number is only kept.</summary>
    [TestMethod]
    public async Task NumberOfAStageWithoutEnemiesIsNeitherSentNorNamedNorChecked()
    {
        StartTrainingDto? sent = null;
        api.StartTraining = (training, _, _) =>
        {
            sent = training;
            throw TestData.Refused("seed", "Enough for this test.");
        };
        form.Stages[1].TypedEnemyCount = 51;
        form.Stages[1].IsMarked = false;

        Assert.AreEqual((0, "PPO hero 30x30 b20 r5 s3 e3s"), (form.Stages[1].EnemyCount, form.Name));
        await form.StartAsync();
        Assert.AreSequenceEqual([null, null, null], sent!.Stages!.Select(stage => stage!.EnemyCount));

        form.Stages[1].TypedEnemyCount = 7;
        form.Stages[1].IsMarked = true;
        Assert.AreEqual((7, "PPO hero 30x30 b20 r5 s3 e3sm"), (form.Stages[1].EnemyCount, form.Name));
        form.DropFailure();
        await form.StartAsync();
        Assert.AreSequenceEqual([null, 7, null], sent!.Stages!.Select(stage => stage!.EnemyCount));
    }

    /// <summary>AC-2: the number that was typed meanwhile is stronger than the answer, and so is a setting that was changed back.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OutdatedAnswerOfAnAutomaticProposalIsDropped(bool isFailure)
    {
        var answers = new Queue<TaskCompletionSource<IReadOnlyList<ProposedStageDto>>>();
        var following = form.FollowSettingsAsync(ReadAsync);
        form.SetEnemyValue(5);
        form.SetEnemyValue(3);
        form.Stages[1].TypedEnemyCount = 6;

        Answer(answers.Dequeue());
        await following;

        Assert.IsEmpty(answers);
        AssertNumbers(3, 6, 9);
        Assert.IsNull(form.ProposalFailure);
        Assert.IsFalse(form.NeedsProposal);

        // Without the number the rows are still those for no enemies, so they are asked for again.
        form.Stages[1].TypedEnemyCount = null;
        Assert.IsTrue(form.NeedsProposal);
        following = form.FollowSettingsAsync(ReadAsync);
        form.EnemySpeed = 4;
        form.EnemySpeed = 2;
        Answer(answers.Dequeue());
        Assert.HasCount(1, answers);
        Assert.HasCount(3, form.Stages);
        answers.Dequeue().SetResult([new(50, 10, 700, 5, true, 1)]);
        await following;
        Assert.AreEqual(50, form.Stages.Single().Width);

        Task<IReadOnlyList<ProposedStageDto>> ReadAsync(ProposedStagesQueryDto query)
        {
            answers.Enqueue(new TaskCompletionSource<IReadOnlyList<ProposedStageDto>>());
            return answers.Last().Task;
        }

        void Answer(TaskCompletionSource<IReadOnlyList<ProposedStageDto>> answer)
        {
            if (isFailure)
            {
                answer.SetException(new ApiException(ErrorCodes.Unexpected, 500));
            }
            else
            {
                answer.SetResult([new(99, 99, 700, 5, true, 1)]);
            }
        }
    }

    [TestMethod]
    public async Task ProposalOfTheUserRemovesTypedNumbersAndAFailedOneDoesNot()
    {
        form.Stages[0].TypedEnemyCount = 3;
        await form.ProposeAsync(_ => throw new ApiException(ErrorCodes.Unexpected, 500));
        Assert.AreEqual(3, form.Stages[0].TypedEnemyCount);
        Assert.EndsWith("e3sm", form.Name!);

        await form.ProposeAsync(_ => Task.FromResult(TestData.ProposedStages));
        Assert.IsTrue(form.Stages.All(stage => stage.TypedEnemyCount is null));
        Assert.EndsWith("e3s", form.Name!);
    }

    /// <summary>The blocks count only for the room of the enemies.</summary>
    [TestMethod]
    public async Task ProposalKnowsTheBlockShareOnlyWithEnemies()
    {
        List<ProposedStagesQueryDto> asked = [];
        form.BlockSharePercent = 35;
        await form.FollowSettingsAsync(ReadAsync);
        form.BlockSharePercent = 51;
        Assert.IsFalse(form.CanPropose);
        form.BlockSharePercent = 36;
        await form.FollowSettingsAsync(ReadAsync);
        form.SetEnemyValue(0);
        await form.ProposeAsync(ReadAsync);

        Assert.AreSequenceEqual([35, 36, null], asked.Select(query => query.BlockSharePercent));

        Task<IReadOnlyList<ProposedStageDto>> ReadAsync(ProposedStagesQueryDto query)
        {
            asked.Add(query);
            return Task.FromResult(TestData.ProposedStages);
        }
    }

    [TestMethod]
    [DataRow("0", "Must be 1 to 50.")]
    [DataRow("-1", "Must be 1 to 50.")]
    [DataRow("51", "Must be 1 to 50.")]
    [DataRow("1.5", "Must be a whole number.")]
    [DataRow("1", null)]
    [DataRow("44", null)]
    [DataRow("45", "At most 44 are possible.")]
    public void TypedNumberIsChecked(string text, string? error)
    {
        var typed = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        form.Stages[0].TypedEnemyCount = typed;

        Assert.AreEqual(error, form.GetEnemyCountError(form.Stages[0], typed));
        Assert.IsNull(form.GetEnemyValueError(3));
    }

    /// <summary>AC-9: the table of requirement 7.</summary>
    [TestMethod]
    [DataRow(2, 1, 1, 20, "no enemy fits")]
    [DataRow(3, 1, 1, 50, "at most 1")]
    [DataRow(2, 2, 1, 20, "at most 2")]
    [DataRow(3, 3, 1, 50, "at most 4")]
    [DataRow(5, 5, 1, 20, "at most 19")]
    [DataRow(5, 5, 3, 20, "at most 8")]
    [DataRow(10, 1, 2, 20, "at most 7")]
    [DataRow(10, 10, 5, 20, "at most 44")]
    [DataRow(10, 10, 9, 20, "at most 8")]
    [DataRow(10, 10, 1, 20, "at most 50")]
    [DataRow(5, 5, 5, 20, "no enemy fits")]
    public void StageShowsItsRoom(int width, int height, int distance, int blocks, string expected)
    {
        (form.EnemyDistance, form.BlockSharePercent) = (distance, blocks);
        (form.Stages[1].Width, form.Stages[1].Height) = (width, height);

        Assert.AreEqual(expected, form.Stages[1].EnemyRoom!.Hint);
        form.EnemyDistance = null;
        Assert.IsNull(form.Stages[1].EnemyRoom!.Hint);
    }

    /// <summary>Requirements 3 and 7: the rule counts only where nothing is typed, and the error names the stage that decides.</summary>
    [TestMethod]
    public void RuleIsCheckedOnlyWhereItIsUsed()
    {
        form.SetEnemyWay(EnemyWay.FixedNumber);
        form.EnemyDistance = 9;
        form.SetEnemyValue(10);
        Assert.AreEqual(
            "Gives 10 enemies in stage 1 with 10x10, but at most 8 are possible. The largest value there is 8.",
            form.GetEnemyValueError(10));
        form.Stages[0].TypedEnemyCount = 8;
        Assert.IsNull(form.GetEnemyValueError(10));
        form.EnemyDistance = 5;
        Assert.IsNull(form.GetEnemyValueError(10));
        Assert.AreEqual("at most 44", form.Stages[0].EnemyRoom!.Hint);
    }

    /// <summary>AC-12: distance, number, turns, and only one of them.</summary>
    [TestMethod]
    public void DistanceNumberAndTurnsGiveOneErrorInThisOrder()
    {
        var stage = form.Stages[0];
        (stage.Width, stage.Height, stage.TypedEnemyCount) = (3, 1, 50);
        AssertErrors(distance: true, number: false, turns: false);
        Assert.StartsWith(
            "Is 5, but must be smaller than the width of every stage with enemies, and stage 1 has 3: ", form.GetEnemyDistanceError(5));

        form.EnemyDistance = 2;
        AssertErrors(distance: false, number: true, turns: false);
        Assert.AreEqual(("no enemy fits", "No enemy fits at this distance."), (stage.EnemyRoom!.Hint, form.GetEnemyCountError(stage, 50)));

        (stage.Width, stage.Height) = (30, 30);
        AssertErrors(distance: false, number: false, turns: true);

        // Without enemies any distance is right.
        (stage.Width, stage.Height, stage.IsMarked) = (2, 1, false);
        Assert.IsNull(form.GetEnemyDistanceError(2));

        void AssertErrors(bool distance, bool number, bool turns) => Assert.AreEqual(
            (distance, number, turns),
            (form.GetEnemyDistanceError(form.EnemyDistance) is not null,
                form.GetEnemyCountError(stage, stage.TypedEnemyCount) is not null,
                form.GetTurnsError(stage, 3_000) is not null));
    }

    /// <summary>AC-5: the typed number counts for the steps of all actors.</summary>
    [TestMethod]
    public void TurnsAreLimitedByTheNumberThatCounts()
    {
        form.SetEnemyWay(EnemyWay.FixedNumber);
        form.SetEnemyValue(5);
        var stage = form.Stages[2];
        (stage.Width, stage.Height) = (150, 100);
        Assert.IsNull(form.GetTurnsError(stage, 3_000));

        stage.TypedEnemyCount = 50;

        Assert.StartsWith("At most 970: ", form.GetTurnsError(stage, 3_000));
        Assert.IsNull(form.GetTurnsError(stage, 970));
    }

    /// <summary>Simulation refuses it, so the code is another one than that of the validators of Host.</summary>
    [TestMethod]
    public async Task RefusedNumberStaysAtItsRowUntilTheRoomChanges()
    {
        api.StartTraining = (_, _, _) =>
            throw TestData.Refused("stages[1].enemyCount", "Not this one.", ErrorCodes.InvalidEpisodeSetup);
        var stage = form.Stages[1];
        stage.TypedEnemyCount = 7;
        await form.StartAsync();

        Assert.AreEqual("Not this one.", form.GetEnemyCountError(stage, 7));
        form.Remove(form.Stages[0]);
        Assert.AreEqual("Not this one.", form.GetEnemyCountError(stage, 7));
        Assert.IsNull(form.GetEnemyCountError(stage, 6));
        form.EnemyDistance = 4;
        Assert.IsNull(form.GetEnemyCountError(stage, 7));
    }

    /// <summary>AC-6 and AC-8: the stages are copied as they are, and only the size for a new proposal has its own minimum.</summary>
    [TestMethod]
    public void CopyHasTheSameTypedNumbersAndTheSmallStages()
    {
        var stage = TestData.CreateStage(1) with { WithEnemies = true, EnemyCount = 2 };
        var copy = CreateForm();
        copy.FillWith(TestData.CreateTraining(
            5,
            TrainingStates.Completed,
            TestData.CreateStage(1) with { Width = 2, Height = 1 },
            stage with { Width = 9, Height = 4, IsEnemyCountTyped = true },
            stage with { Width = 9, Height = 4 }) with
        {
            Enemies = TestData.NoEnemies with { Count = 2, Brain = "Chaser", Distance = 1 },
        });

        Assert.AreSequenceEqual([null, 2m, null], copy.Stages.Select(item => item.TypedEnemyCount));
        Assert.AreEqual((2, 1), (copy.Stages[0].Width, copy.Stages[0].Height));
        Assert.AreEqual((10, 10), (copy.ProposalWidth, copy.ProposalHeight));
        Assert.EndsWith("e2m", copy.Name!);
        Assert.IsFalse(copy.NeedsProposal);
    }

    private TrainingForm CreateForm() =>
        new(TestData.Options, TestData.ProposedStages, new CommandSender(api, new FakeTimeProvider(TestData.Now)));

    private void AssertNumbers(params int[] expected) =>
        Assert.AreSequenceEqual(expected, form.Stages.Select(stage => stage.EnemyCount!.Value));
}
