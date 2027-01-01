using System.Globalization;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Settings, rollouts, rewards, stages and errors of a training (spec 0013, requirements 2 to 5, 12 and 14).</summary>
[TestClass]
public sealed class TrainingRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    public static IEnumerable<TestDataRow<(StartTrainingCommand Command, string Setting)>> Invalid =>
    [
        Case(new TrainingSettings { BlockSharePercent = -1 }, "BlockSharePercent"),
        Case(new TrainingSettings { BlockSharePercent = 51 }, "BlockSharePercent"),
        Case(new TrainingSettings { ActorSpeed = 0 }, "ActorSpeed"),
        Case(new TrainingSettings { ActorSpeed = 11 }, "ActorSpeed"),
        new((new StartTrainingCommand(new TrainingSettings { ActorSpeed = 0 }, 1, []), "ActorSpeed")),
        Case(new TrainingSettings { VisionRadius = 0 }, "VisionRadius"),
        Case(new TrainingSettings { VisionRadius = 11 }, "VisionRadius"),
        Case(new TrainingSettings { ExitReward = 0.09m }, "ExitReward"),
        Case(new TrainingSettings { ExitReward = 100.01m }, "ExitReward"),
        Case(new TrainingSettings { ExitReward = 1.001m }, "ExitReward"),
        Case(new TrainingSettings { Penalty = -100.01m }, "Penalty"),
        Case(new TrainingSettings { Penalty = 0.01m }, "Penalty"),
        Case(new TrainingSettings { ThresholdPercent = 0 }, "ThresholdPercent"),
        Case(new TrainingSettings { ThresholdPercent = 101 }, "ThresholdPercent"),
        Case([], "Stages"),
        Case([.. Enumerable.Repeat(new TrainingStageSettings(10, 10, 100, 1), 11)], "Stages"),
        Case([new(10, 10, 100, 1), new(1, 10, 100, 1)], "Stages[1].Width"),
        Case([new(10, 10, 100, 1), new(151, 10, 100, 1)], "Stages[1].Width"),
        Case([new(10, 0, 100, 1)], "Stages[0].Height"),
        Case([new(10, 101, 100, 1)], "Stages[0].Height"),
        Case([new(10, 10, 100, 6667), new(10, 101, 100, 1)], "Stages[1].Height"),
        Case([new(10, 10, 99, 1), new(20, 20, 100, 1), new(30, 30, 100, 1)], "Stages[0].Episodes"),
        Case([new(10, 10, 100, 1), new(20, 20, 1_000_001, 1), new(30, 30, 100, 1)], "Stages[1].Episodes"),
        Case([new(10, 10, 100, 1), new(20, 20, 100, 1), new(30, 30, 100, 0)], "Stages[2].MaxTurns"),
        Case([new(10, 10, 100, 1), new(20, 20, 100, 1), new(30, 30, 100, 10_001)], "Stages[2].MaxTurns"),
        Case([new(10, 10, 100, 1), new(20, 20, 100, 6667), new(30, 30, 100, 1)], "Stages[1].MaxTurns"),
        new((new StartTrainingCommand(new(), 1, Name: ""), "Name")),
        new((new StartTrainingCommand(new(), 1, Name: " a"), "Name")),
        new((new StartTrainingCommand(new(), 1, Name: new string('a', 51)), "Name")),
        new((new StartTrainingCommand(new(), 1, RequestKey: ""), "RequestKey")),
    ];

    [TestMethod]
    [DynamicData(nameof(Invalid))]
    public void SettingOutsideItsLimitsIsRefused((StartTrainingCommand Command, string Setting) item)
    {
        var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(item.Command));

        Assert.AreEqual(item.Setting, exception.Setting);
    }

    [TestMethod]
    public void LimitsAreAccepted()
    {
        var lowest = new TrainingSettings
        {
            BlockSharePercent = 0, ActorSpeed = 1, VisionRadius = 1, ExitReward = 0.1m, Penalty = -100, ThresholdPercent = 1,
        };
        var highest = new TrainingSettings
        {
            BlockSharePercent = 50, ActorSpeed = 10, VisionRadius = 10, ExitReward = 100, Penalty = 0, ThresholdPercent = 100,
        };

        Assert.HasCount(1, Create(new StartTrainingCommand(lowest, 1, [new(10, 10, 100, 10_000)], "a")).Stages);
        Assert.HasCount(10, Create(new StartTrainingCommand(
            highest, 1, [.. Enumerable.Repeat(new TrainingStageSettings(150, 100, 100, 2000), 10)], new string('a', 50))).Stages);
        Assert.AreEqual(1, Create(new StartTrainingCommand(
            lowest with { ActorSpeed = 2 }, 1, [new(10, 10, 1_000_000, 10_000)])).Stages[0].Games);
    }

    [TestMethod]
    public void OmittedSettingsGetTheDefaults()
    {
        var training = Create(new StartTrainingCommand(new TrainingSettings(), 5));

        Assert.AreEqual("PPO 30x30 b20 r5 s3 #3", training.Name);
        Assert.AreSequenceEqual(
            [
                (new TrainingStageSettings(10, 10, 10_000, 200), 8, 2048),
                (new TrainingStageSettings(20, 20, 10_000, 400), 4, 3600),
                (new TrainingStageSettings(30, 30, 10_000, 600), 3, 5400),
            ],
            training.Stages.Select(stage => (stage.Settings, stage.Games, stage.StepsPerGame)));
    }

    [TestMethod]
    [DataRow("10x50 50x10 20x20", "10x50")]
    [DataRow("20x20 50x10 10x50", "50x10")]
    [DataRow("150x10 40x40 10x10", "40x40")]
    public void NameHasTheLargestStage(string sizes, string largest)
    {
        TrainingStageSettings[] stages =
        [
            .. sizes.Split(' ').Select(size => size.Split('x').Select(int.Parse).ToArray())
                .Select(size => new TrainingStageSettings(size[0], size[1], 100, 1)),
        ];

        Assert.AreEqual($"PPO {largest} b20 r5 s3 #3", Create(new StartTrainingCommand(new TrainingSettings(), 1, stages)).Name);
    }

    private static readonly ActorId Hero = new(0);

    private static EpisodeResult End(EpisodeOutcome outcome, ActorId? caughtBy = null) =>
        new(outcome, 1, 1, 0, 1, 1) { CaughtBy = caughtBy };

    private static TrainingReward CreateReward(decimal exitReward, decimal penalty, int maxTurns, int speed) =>
        TrainingReward.Create(
            ActorSide.Hero,
            new TrainingSettings { ExitReward = exitReward, Penalty = penalty, ActorSpeed = speed },
            maxTurns);

    [TestMethod]
    [DataRow(100, 2048, 8)]
    [DataRow(600, 2048, 8)]
    [DataRow(682, 2048, 8)]
    [DataRow(683, 2049, 7)]
    [DataRow(1200, 3600, 4)]
    [DataRow(1800, 5400, 3)]
    [DataRow(2730, 8190, 2)]
    [DataRow(2731, 8193, 1)]
    [DataRow(3000, 9000, 1)]
    [DataRow(6000, 18_000, 1)]
    [DataRow(20_000, 60_000, 1)]
    public void RolloutHasTheSizeOfItsLongestEpisode(int longestEpisode, int stepsPerGame, int games) =>
        Assert.AreEqual(new RolloutSize(games, stepsPerGame), RolloutSize.Calculate(longestEpisode));

    [TestMethod]
    [DataRow(15, 0.975)]
    [DataRow(300, 0.5)]
    public void EpisodeWithTheExitGetsItsRewardWithoutTheUsedSteps(int moves, double expected)
    {
        var reward = CreateReward(exitReward: 1, penalty: -1, maxTurns: 200, speed: 3);

        var sum = Enumerable.Range(0, moves).Sum(
            move => (double)reward.Calculate(
                Hero, ActorAction.Up, 3 - (move % 3), hitWall: false, move == moves - 1 ? End(EpisodeOutcome.ExitReached) : null));

        Assert.AreEqual(expected, sum, 0.0001);
    }

    [TestMethod]
    [DataRow(new[] { ActorAction.Stay })]
    [DataRow(new[] { ActorAction.Up })]
    [DataRow(new[] { ActorAction.Up, ActorAction.Stay })]
    public void EpisodeWithoutTheExitSumsUpToThePenalty(ActorAction[] turn)
    {
        const int speed = 3;
        foreach (var penalty in new[] { -1m, -2m, 0m })
        {
            foreach (var stage in ProposedStages.Create(150, 100, new TrainingSettings { ActorSpeed = speed }))
            {
                var reward = CreateReward(exitReward: 5, penalty, stage.MaxTurns, speed);
                double sum = 0;
                for (var number = 0; number < stage.MaxTurns; number++)
                {
                    var left = speed;
                    for (var step = 0; left > 0; step++)
                    {
                        var action = turn[step % turn.Length];
                        sum += reward.Calculate(Hero, action, left, hitWall: false, end: null);
                        left = action == ActorAction.Stay ? 0 : left - 1;
                    }
                }

                Assert.AreEqual((double)penalty, sum, 0.0001, $"{stage}");
            }
        }
    }

    [TestMethod]
    [DataRow("55 55 55", "Reached Reached Reached", false)]
    [DataRow("54 54", "NotReached NotReached Waiting", true)]
    [DataRow("54 55 54", "NotReached Reached NotReached", false)]
    [DataRow("55 54 54", "Reached NotReached NotReached", true)]
    public void TwoStagesOneAfterAnotherBelowTheThresholdEndTheTraining(string percents, string states, bool isReason)
    {
        var training = CreateRunning();
        foreach (var percent in percents.Split(' ').Select(text => int.Parse(text, CultureInfo.InvariantCulture)))
        {
            Assert.AreEqual(TrainingState.Running, training.State);
            training.SetProgress(new StageCounts(10_000, 100, percent, 1000), TimeSpan.FromSeconds(1));
            training.FinishStage(Now);
        }

        Assert.AreEqual((TrainingState.Completed, isReason, Now), (training.State, training.ThresholdNotReached, training.Ended));
        Assert.AreEqual(states, string.Join(' ', training.Stages.Select(stage => stage.State)));
    }

    [TestMethod]
    [DataRow(550, TrainingStageState.Reached)]
    [DataRow(549, TrainingStageState.NotReached)]
    public void ShareIsNotRoundedForTheThreshold(int won, TrainingStageState expected)
    {
        var training = CreateRunning();
        training.SetProgress(new StageCounts(10_000, 1000, won, 1000), TimeSpan.Zero);

        training.FinishStage(Now);

        Assert.AreEqual(expected, training.Stages[0].State);
        Assert.AreEqual(TrainingStageState.Running, training.Stages[1].State);
    }

    [TestMethod]
    public void OnlyTheLastThousandEpisodesDecide()
    {
        var outcomes = new StageOutcomes(enemyCount: 0);
        Add(1500, EpisodeOutcome.ExitReached, 50);
        Assert.AreEqual(Counts(1500, 1000, 1000, 50_000, steps: 50_000), outcomes.Counts);

        Add(600, EpisodeOutcome.TurnLimitReached, 7);
        Assert.AreEqual(Counts(2100, 1000, 400, 20_000, steps: 24_200), outcomes.Counts);

        Add(100, EpisodeOutcome.ExitReached, 3);
        Assert.AreEqual(Counts(2200, 1000, 400, 15_300, steps: 19_500), outcomes.Counts);

        static StageCounts Counts(long episodes, int latest, int won, long wonSteps, long steps) =>
            new(episodes, latest, won, wonSteps) { LatestSteps = steps, LatestCollisions = CollisionSums.Zero };

        void Add(int count, EpisodeOutcome outcome, int steps)
        {
            for (var number = 0; number < count; number++)
            {
                outcomes.Add(new EpisodeResult(outcome, 1, steps, 0, 1, 1), placedEnemies: 0);
            }
        }
    }

    [TestMethod]
    public void FailureKeepsTheEndOfTheTextAndWhatWasSavedLast()
    {
        var training = CreateRunning();
        training.SetProgress(new StageCounts(123, 123, 1, 1), TimeSpan.Zero);

        training.Fail(TrainingFailureReason.TrainerFailed, Now, "trace", new string('x', 6000) + "\0" + new string('y', 3999));

        Assert.AreEqual(
            new TrainingFailure(TrainingFailureReason.TrainerFailed, Now, 1, 123, "trace", "x" + new string('y', 3999)),
            training.Failure);
        Assert.AreEqual(TrainingStageState.Running, training.Stages[0].State);
    }

    [TestMethod]
    public void TextIsNotCutInsideACharacter()
    {
        var training = CreateRunning();

        training.Fail(TrainingFailureReason.TrainerFailed, Now, null, "\U0001F600" + new string('y', 3999));

        Assert.AreEqual(new string('y', 3999), training.Failure!.TrainerText);
    }

    [TestMethod]
    public void FailureBeforeTheFirstStageHasNoStage()
    {
        var training = Create(new StartTrainingCommand(new TrainingSettings(), 5));
        training.Start(Now);

        training.Fail(TrainingFailureReason.Interrupted, Now);

        Assert.AreEqual(new TrainingFailure(TrainingFailureReason.Interrupted, Now, null, null, null, null), training.Failure);
    }

    [TestMethod]
    [DataRow(0L, 9181361307840665691)]
    [DataRow(1234567L, 8572103757768646025)]
    [DataRow(-1L, -8581265042599672517)]
    public void TrainingHasOtherEpisodeSeedsThanASeries(long seed, long first)
    {
        Assert.AreEqual(first, EpisodeSeed.DeriveForTraining(seed, 1));
        Assert.IsTrue(Enumerable.Range(1, 1000).All(
            number => EpisodeSeed.DeriveForTraining(seed, number) != EpisodeSeed.Derive(seed, number)));
    }

    private static TestDataRow<(StartTrainingCommand Command, string Setting)> Case(TrainingSettings settings, string setting) =>
        new((new StartTrainingCommand(settings, 1), setting));

    private static TestDataRow<(StartTrainingCommand Command, string Setting)> Case(
        TrainingStageSettings[] stages, string setting) =>
        new((new StartTrainingCommand(new TrainingSettings(), 1, stages), setting));

    private static Training Create(StartTrainingCommand command) => Training.Create(3, command, 1, Now);

    private static Training CreateRunning()
    {
        var training = Create(new StartTrainingCommand(new TrainingSettings(), 5));
        training.Start(Now);
        training.StartFirstStage(new TrainerStarted(new Dictionary<string, string>(), new Dictionary<string, string>()));
        return training;
    }
}
