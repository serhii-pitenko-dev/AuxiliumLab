using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Application.Queries.GetExperiment;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The list, one experiment, its state and counts, and its time left (spec 0022, requirements 15, 16 and 19).</summary>
[TestClass]
public sealed class ExperimentQueryTests
{
    private static readonly StartTrainingCommand Short = TrainingRunTests.Create(maxTurns: 100, stages: 1);

    /// <summary>AC-19.</summary>
    [TestMethod]
    [DataRow(4, 4, 0, 0, 0, ExperimentState.Queued, 4, 0, 0, DisplayName = "All wait")]
    [DataRow(4, 3, 1, 0, 0, ExperimentState.Running, 4, 0, 0, DisplayName = "The first runs")]
    [DataRow(4, 1, 1, 1, 0, ExperimentState.Running, 3, 1, 1, DisplayName = "One runs, one was deleted")]
    [DataRow(4, 2, 0, 1, 1, ExperimentState.Running, 4, 2, 0, DisplayName = "Between two variants")]
    [DataRow(4, 0, 1, 0, 0, ExperimentState.Running, 1, 0, 3, DisplayName = "Only the running one is left")]
    [DataRow(4, 0, 0, 4, 0, ExperimentState.Ended, 4, 4, 0, DisplayName = "All completed")]
    [DataRow(4, 0, 0, 0, 4, ExperimentState.Ended, 4, 4, 0, DisplayName = "All failed")]
    [DataRow(4, 0, 0, 1, 1, ExperimentState.Ended, 2, 2, 2, DisplayName = "Stopped")]
    [DataRow(4, 3, 0, 0, 0, ExperimentState.Queued, 3, 0, 1, DisplayName = "The first was deleted, the others wait")]
    public void StateAndCountsFollowFromTheTrainingsThatAreLeft(
        int variants, int queued, int running, int completed, int failed, ExperimentState state, int left, int ended, int deleted)
    {
        var status = new ExperimentStatus(variants, queued, running, completed, failed);

        Assert.AreEqual((state, left, ended, deleted), (status.State, status.Left, status.Ended, status.Deleted));
    }

    /// <summary>AC-22, by hand: one that runs for 120 s and two that wait. A training of 100.5 s is not one of 100 s.</summary>
    [TestMethod]
    [DataRow(new double[0], 60 + (2 * 180), DisplayName = "None has completed")]
    [DataRow(new double[] { 100, 200 }, 60 + (2 * 150))]
    [DataRow(new double[] { 100.5 }, 60 + (2 * 100.5))]
    public void RestIsTheRunningTrainingAndTheAverageForEveryWaitingOne(double[] completed, double expected)
    {
        SavedTraining[] trainings =
        [
            .. completed.Select(seconds => Create(TrainingState.Completed, (TrainingStageState.Reached, seconds))),

            // It does not count, whatever its time is.
            Create(TrainingState.Failed, (TrainingStageState.Running, 9999)),
            Create(TrainingState.Running, (TrainingStageState.Reached, 20), (TrainingStageState.Running, 100)),
            Create(TrainingState.Queued, (TrainingStageState.Waiting, 0)),
            Create(TrainingState.Queued, (TrainingStageState.Waiting, 0)),
        ];

        Assert.AreEqual(new ExperimentTimeLeft(expected), Find(trainings, new(TimeLeftState.Known, 60, null, 34, 3, 1)));
    }

    /// <summary>The training stops before its last stage, so its time is that of the stages that it has played.</summary>
    [TestMethod]
    public void TrainingThatEndedEarlyCountsToo() => Assert.AreEqual(
        new ExperimentTimeLeft(60 + 50),
        Find(
            [
                Create(
                    TrainingState.Completed,
                    (TrainingStageState.NotReached, 20), (TrainingStageState.NotReached, 30), (TrainingStageState.Waiting, 0)),
                Create(TrainingState.Running, (TrainingStageState.Running, 1)),
                Create(TrainingState.Queued, (TrainingStageState.Waiting, 0)),
            ],
            new(TimeLeftState.Known, 60, null, 34, 3, 1)));

    /// <summary>R of requirement 19. The training has run for 10 s, and another one waits.</summary>
    [TestMethod]
    [DataRow(true, TimeLeftState.Known, 5.0, 30.0, 30 + 40.0, DisplayName = "The whole training, not the stage")]
    [DataRow(false, TimeLeftState.Known, 5.0, null, 5 + 15.0, DisplayName = "The last stage")]
    [DataRow(false, TimeLeftState.Finishing, null, null, 0 + 10.0, DisplayName = "The last stage is finishing")]
    [DataRow(true, TimeLeftState.Finishing, null, 25.0, 25 + 35.0, DisplayName = "Finishing with a stage to come")]
    [DataRow(true, TimeLeftState.Finishing, null, null, null, DisplayName = "Finishing, and the speed is not known")]
    [DataRow(true, TimeLeftState.NotKnown, null, null, null, DisplayName = "A new stage")]
    [DataRow(false, TimeLeftState.NotKnown, null, null, null, DisplayName = "A new last stage")]
    public void TimeOfTheRunningTrainingIsThatOfAllItsStages(
        bool hasWaitingStage, TimeLeftState state, double? stage, double? training, double? expected)
    {
        (TrainingStageState, double)[] stages = [(TrainingStageState.Running, 10)];
        var running = Create(
            TrainingState.Running, hasWaitingStage ? [.. stages, (TrainingStageState.Waiting, 0)] : stages);

        Assert.AreEqual(
            new ExperimentTimeLeft(expected),
            Find(
                [running, Create(TrainingState.Queued, (TrainingStageState.Waiting, 0))],
                new(state, stage, training, 0, 0, null)));
    }

    [TestMethod]
    public void WithoutARunningTrainingThereIsNoTime() => Assert.IsNull(Find(
        [
            Create(TrainingState.Completed, (TrainingStageState.Reached, 5)),
            Create(TrainingState.Queued, (TrainingStageState.Waiting, 0)),
        ],
        TimeLeft.NotKnown));

    /// <summary>
    /// AC-20: the shares of two stages with the most episodes can be compared as they are. Different ones never become equal, and
    /// equal ones of different counts always do. Tried for all pairs of neighbours.
    /// </summary>
    [TestMethod]
    public void SharesAreExactEnoughToBeCompared()
    {
        Assert.IsGreaterThan(GetRate(332, 997), GetRate(333, 1000));
        Assert.AreEqual(GetRate(1, 3), GetRate(333, 999));

        var shares = new Dictionary<(int, int), double>();
        for (var of = 1; of <= TrainingLimits.LatestEpisodes; of++)
        {
            for (var count = 0; count <= of; count++)
            {
                var divisor = GetDivisor(count, of);
                var value = (double)count / of;
                Assert.AreEqual(shares.GetValueOrDefault((count / divisor, of / divisor), value), value);
                shares[(count / divisor, of / divisor)] = value;
            }
        }

        Assert.HasCount(shares.Count, shares.Values.Distinct());

        static double GetRate(int won, int episodes) => (Create(
            TrainingState.Completed, (TrainingStageState.Reached, 1)).Stages[0] with { LatestWon = won, LatestEpisodes = episodes })
            .ToProgress().FoundExitRate!.Value;

        static int GetDivisor(int a, int b) => b == 0 ? a : GetDivisor(b, a % b);
    }

    /// <summary>AC-19, AC-22 in a whole run: every message takes a second, and the third variant waits for the test.</summary>
    [TestMethod]
    public async Task ListAndPageFollowTheRun()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Brain.Holds = _ => true;
        var series = await host.StartAsync(episodes: 1, seed: 999);
        await host.Brain.UntilStartedAsync(1);
        var held = host.Trainer.Hold(message => host.Trainer.Sessions.Count == 3 && message.Number == 50);
        var hold = host.Trainer.OnMessage;
        host.Trainer.OnMessage = message =>
        {
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            return host.Trainer.Sessions.Count == 2 && message.Number == 50
                ? throw new TrainerFailedException("planned")
                : hold(message);
        };
        var single = await host.StartTrainingAsync(Short with { Name = "Alone", Seed = 6 });
        var id = (await host.StartExperimentAsync(CreateCommand(4) with { Name = "Mine" })).Id;
        var ids = host.Store.GetVariants(id).Select(training => training.Id).ToArray();

        var waiting = await AssertStatusAsync(new ExperimentStatus(4, 4, 0, 0, 0));
        Assert.IsNull(waiting.TimeLeft);
        Assert.AreEqual(("Mine", id), (waiting.Name, waiting.Id));
        Assert.AreSequenceEqual([VaryingSetting.ExitReward], waiting.VaryingSettings);
        Assert.AreSequenceEqual([2, 3, 4, 5], waiting.Variants.Select(item => item.Training.Queue!.Before));

        await host.CancelTrainingAsync(single);
        await host.CancelTrainingAsync(ids[3]);
        await host.CancelAsync(series);
        await held.Reached;

        var running = await AssertStatusAsync(new ExperimentStatus(4, 0, 1, 1, 1));
        Assert.AreSequenceEqual([1, 2, 3], running.Variants.Select(item => item.Variant), "The fourth is a gap.");
        Assert.AreEqual(new ExperimentTimeLeft(null), running.TimeLeft);
        Assert.AreEqual(TimeLeft.NotKnown, running.Variants[2].Training.TimeLeft);

        await host.RenameTrainingAsync(ids[1], "Trial v9");
        var renamed = (await host.GetExperimentAsync(id)).Variants[1];
        Assert.AreEqual((2, "Trial v9", new TrainingExperiment(id, "Mine", 2)), (renamed.Variant, renamed.Training.Name, renamed.Training.Experiment));

        held.Release();
        await host.Store.UntilTrainingStateAsync(ids[2], TrainingState.Completed);
        Assert.IsNull((await AssertStatusAsync(new ExperimentStatus(4, 0, 0, 2, 1))).TimeLeft);

        var alone = await host.StartTrainingAsync(Short with { Name = "Alone", Seed = 7 });
        Assert.IsNull((await host.GetTrainingAsync(alone)).Experiment);
        Assert.AreSequenceEqual(
            [null, 3, 2, 1], (await host.ListTrainingsAsync()).Items.Select(training => training.Experiment?.Variant));

        // The page has the same of each training as its own answer.
        async Task<ExperimentProgress> AssertStatusAsync(ExperimentStatus expected)
        {
            var page = await host.GetExperimentAsync(id);
            Assert.AreEqual(expected, page.Status);
            Assert.AreEqual(expected, (await host.ListExperimentsAsync()).Items.Single().Status);
            foreach (var variant in page.Variants)
            {
                var training = await host.GetTrainingAsync(variant.Training.Id);
                Assert.AreEqual(training.Experiment, variant.Training.Experiment);
                Assert.AreEqual(
                    (training.State, training.TimeLeft, training.Points, training.RunningSeconds, training.Queue),
                    (variant.Training.State, variant.Training.TimeLeft, variant.Training.Points, variant.Training.RunningSeconds,
                        variant.Training.Queue));
                Assert.AreEqual(training.Experiment!.Variant, variant.Variant);
            }

            return page;
        }
    }

    [TestMethod]
    public async Task ListIsInPagesWithTheNewestFirst()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Hold(_ => true);
        foreach (var number in Enumerable.Range(1, 3))
        {
            // The last two are created at the same time.
            await host.StartExperimentAsync(CreateCommand(2));
            if (number == 1)
            {
                host.Clock.Advance(TimeSpan.FromSeconds(1));
            }
        }

        var all = await host.ListExperimentsAsync();
        Assert.AreEqual(3, all.Total);
        Assert.AreSequenceEqual([3L, 2L, 1L], all.Items.Select(item => item.Id));
        var page = await host.ListExperimentsAsync(skip: 1, take: 1);
        Assert.AreEqual((2L, 3), (page.Items.Single().Id, page.Total));
        var behind = await host.ListExperimentsAsync(skip: 3);
        Assert.IsEmpty(behind.Items);
        Assert.AreEqual(3, behind.Total);
    }

    [TestMethod]
    public async Task UnknownExperimentAndLostDatabaseHaveTheirOwnErrors()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        await Assert.ThrowsExactlyAsync<ExperimentNotFoundException>(() => host.GetExperimentAsync(5));
        host.Store.Available = false;
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.GetExperimentAsync(5));
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.ListExperimentsAsync());
    }

    private static StartExperimentCommand CreateCommand(int variants) => new(
        [.. Enumerable.Range(1, variants).Select(number => new ExperimentVariant(Short.Settings with { ExitReward = number }))],
        [VaryingSetting.ExitReward],
        Short.Seed,
        Short.Stages);

    /// <param name="ofRunning">What is known of the running one.</param>
    private static ExperimentTimeLeft? Find(SavedTraining[] trainings, TimeLeft ofRunning) => TimeLeftOfExperiment.Find(
        trainings, [.. trainings.Select(training => training.State == TrainingState.Running ? ofRunning : null)]);

    private static SavedTraining Create(TrainingState state, params (TrainingStageState State, double Seconds)[] stages) =>
        SavedTrainingTests.Create([
            .. stages.Select((stage, index) => SavedTrainingTests.Stage(index + 1, 0, stage.Seconds) with { State = stage.State }),
        ]) with { State = state };
}
