using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Spec 0021, requirement 9, in a whole run. The hero only stays, so 8 games end together after 64 messages, and the trainer learns
/// after 2,048 messages, which are 256 episodes. Every message takes a second.
/// </summary>
[TestClass]
public sealed class TrainingTimeLeftTests
{
    private const int Episodes = 1300;

    [TestMethod]
    public async Task TimeLeftFollowsTheLatestLearningsUntilTheRunEnds()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;
        var held = new Dictionary<(int Stage, int Number), HeldAccess>
        {
            [(1, 4097)] = new(), [(1, 6145)] = new(), [(1, 8193)] = new(), [(1, 10_432)] = new(), [(2, 1)] = new(),
        };
        host.Trainer.OnMessage = async message =>
        {
            // The first learning is slow.
            host.Clock.Advance(TimeSpan.FromSeconds((message.Stage, message.Number) == (1, 1) ? 1001 : 1));
            if (held.TryGetValue((message.Stage, message.Number), out var access)
                && await access.WaitAsync().WaitAsync(message.CancellationToken) is { } failure)
            {
                throw failure;
            }
        };
        var command = TrainingRunTests.Create(maxTurns: 64, stages: 2);
        var id = await host.StartTrainingAsync(
            command with { Stages = [.. command.Stages!.Select(stage => stage with { Episodes = Episodes })] });

        Assert.AreEqual(TimeLeft.NotKnown, await GetAsync(1, 4097));

        // 768 episodes in 7,144 s.
        var slow = await GetAsync(1, 6145);
        Assert.AreEqual((TimeLeftState.Known, 768L, 3), (slow!.State, slow.Episodes, slow.Learnings));
        Assert.AreEqual((Episodes - 768) * 7144 / 768.0, slow.StageSeconds!.Value, 1e-6);
        Assert.AreEqual((Episodes + Episodes - 768) * 7144 / 768.0, slow.TrainingSeconds!.Value, 1e-6);

        // 8 s for each episode without the slow one. 1,024 have ended.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 276 * 8, (276 + Episodes) * 8, 768, 3, 8), await GetAsync(1, 8193));

        // 1,304 episodes, but the rollout is played to its end.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, Episodes * 8, 768, 3, 8), await GetAsync(1, 10_432));

        Assert.AreEqual(TimeLeft.NotKnown, await GetAsync(2, 1), "Every stage begins again.");

        held[(2, 1)].SaveThenFail(new InvalidOperationException("planned"));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);
        var failed = await host.GetTrainingAsync(id);
        Assert.AreEqual(TrainingStageState.Running, failed.Stages[1].State);
        Assert.IsNull(failed.TimeLeft);

        // Reads while the run waits, then lets it go on.
        async Task<TimeLeft?> GetAsync(int stage, int number)
        {
            await held[(stage, number)].Reached;
            var left = (await host.GetTrainingAsync(id)).TimeLeft;
            if (stage == 1)
            {
                held[(stage, number)].Release();
            }

            return left;
        }
    }

    /// <summary>
    /// AC-12 with enemies. The hero and the enemy decide one after the other, so an episode has 128 messages, and at message 2,048,
    /// with which episodes end, both have their 8,192 decisions: they learn in the same answer, after 128 episodes in 2,048 s.
    /// </summary>
    [TestMethod]
    public async Task BothSidesLearningInOneAnswerCountOnce()
    {
        var learnings = new List<(ActorSide Side, int Number, int Decisions)>();
        await using var host = await StartHostAsync();
        host.Trainer.GetFigures = (side, number, decisions) =>
        {
            learnings.Add((side, number, decisions));
            return new LearningFigures(decisions, null, null);
        };
        var stops = new Stops(host, (1, 4097), (1, 6145), (1, 8064), (2, 1));
        var id = await host.StartTrainingAsync(CreateWithEnemy(LearningMode.BothAtOnce, stages: 2));

        // Four learnings of a side, but only two answers.
        Assert.AreEqual(TimeLeft.NotKnown, await stops.GetAsync(id, 1, 4097));

        // 384 episodes in 6,144 s.
        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Known, 116 * 16, (116 + 500) * 16, 384, 3, 16), await stops.GetAsync(id, 1, 6145));
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 3).SelectMany(number => new[] { (ActorSide.Hero, number, 8192), (ActorSide.Enemy, number, 8192) }),
            learnings);

        // 504 episodes; the trainer has not answered yet.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, 500 * 16, 384, 3, 16), await stops.GetAsync(id, 1, 8064));
        Assert.AreEqual(TimeLeft.NotKnown, await stops.GetAsync(id, 2, 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        Assert.IsNull((await host.GetTrainingAsync(id)).TimeLeft);
    }

    /// <summary>
    /// Only the enemy decides, so everything goes twice as fast. It catches nobody: the training ends after its second stage, below
    /// the threshold, and the third one waits for ever.
    /// </summary>
    [TestMethod]
    public async Task EnemiesThatLearnAloneAndAnEarlyEnd()
    {
        await using var host = await StartHostAsync();
        var stops = new Stops(host, (1, 2049), (1, 3073), (1, 4032), (2, 3073), (2, 4032));
        var id = await host.StartTrainingAsync(CreateWithEnemy(LearningMode.Enemies, stages: 3));
        var queued = await host.StartTrainingAsync(CreateWithEnemy(LearningMode.Enemies, stages: 1));

        Assert.AreEqual(TimeLeft.NotKnown, await stops.GetAsync(id, 1, 2049));
        Assert.IsNull((await host.GetTrainingAsync(queued)).TimeLeft, "It has not started.");
        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Known, 116 * 8, (116 + 1000) * 8, 384, 3, 8), await stops.GetAsync(id, 1, 3073));
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, 1000 * 8, 384, 3, 8), await stops.GetAsync(id, 1, 4032));
        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Known, 116 * 8, (116 + 500) * 8, 384, 3, 8), await stops.GetAsync(id, 2, 3073));
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, 500 * 8, 384, 3, 8), await stops.GetAsync(id, 2, 4032));

        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        var ended = await host.GetTrainingAsync(id);
        Assert.AreEqual((true, TrainingStageState.Waiting), (ended.ThresholdNotReached, ended.Stages[2].State));
        Assert.IsNull(ended.TimeLeft);
    }

    /// <summary>
    /// Spec 0021, AC-55: stages of different length. The second one reaches its episodes after two learnings, so it finishes without a
    /// full window.
    /// </summary>
    [TestMethod]
    public async Task WaitingStagesOfDifferentLengthCountWithTheirOwnEpisodes()
    {
        await using var host = await StartHostAsync();
        var stops = new Stops(host, (1, 8193), (1, 10_432), (2, 4097), (2, 4800));
        var command = TrainingRunTests.Create(maxTurns: 64, stages: 3);
        int[] episodes = [1300, 600, 1900];
        var id = await host.StartTrainingAsync(
            command with { Stages = [.. command.Stages!.Zip(episodes, (stage, count) => stage with { Episodes = count })] });

        // 1,024 have ended, 8 s for each.
        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Known, 276 * 8, (276 + 600 + 1900) * 8, 768, 3, 8), await stops.GetAsync(id, 1, 8193));
        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Finishing, null, (600 + 1900) * 8, 768, 3, 8), await stops.GetAsync(id, 1, 10_432));
        Assert.AreEqual(TimeLeft.NotKnown, await stops.GetAsync(id, 2, 4097), "Only two learnings.");
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, null, 0, 0, null), await stops.GetAsync(id, 2, 4800));
    }

    /// <summary>The same with enemies: the last stage has no time for the whole training, also while it finishes.</summary>
    [TestMethod]
    public async Task LastStageOfAnotherLengthHasOnlyItsOwnTime()
    {
        await using var host = await StartHostAsync();
        var stops = new Stops(host, (1, 3073), (2, 3073), (2, 5632));
        var command = CreateWithEnemy(LearningMode.Enemies, stages: 2);
        var id = await host.StartTrainingAsync(
            command with { Stages = [command.Stages![0], command.Stages[1] with { Episodes = 700 }] });

        Assert.AreEqual(
            new TimeLeft(TimeLeftState.Known, 116 * 8, (116 + 700) * 8, 384, 3, 8), await stops.GetAsync(id, 1, 3073));
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 316 * 8, null, 384, 3, 8), await stops.GetAsync(id, 2, 3073));

        // 704 episodes.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, null, 384, 3, 8), await stops.GetAsync(id, 2, 5632));
    }

    private static StartTrainingCommand CreateWithEnemy(LearningMode mode, int stages)
    {
        var settings = TrainingDefaults.Get(mode, 1);
        return new(
            settings with { BlockSharePercent = 0, ActorSpeed = 1, Enemies = settings.Enemies with { Speed = 1 } },
            Seed: 5,
            [.. Enumerable.Repeat(new TrainingStageSettings(10, 10, 500, 64, WithEnemies: true), stages)]);
    }

    /// <summary>Everybody only stays.</summary>
    private static async Task<SeriesTestHost> StartHostAsync()
    {
        var host = new SeriesTestHost(decisions: new Staying());
        host.Trainer.Choose = _ => ActorAction.Stay;
        await host.StartReadyWorkerAsync();
        return host;
    }

    /// <summary>Every message takes a second, and the trainer waits before its answer to some of them.</summary>
    private sealed class Stops
    {
        private readonly SeriesTestHost host;
        private readonly Dictionary<(int Stage, int Number), HeldAccess> held;

        public Stops(SeriesTestHost host, params (int Stage, int Number)[] messages)
        {
            this.host = host;
            held = messages.ToDictionary(message => message, _ => new HeldAccess());
            host.Trainer.OnMessage = async message =>
            {
                host.Clock.Advance(TimeSpan.FromSeconds(1));
                if (host.Trainer.Sessions.Count == 1 && held.TryGetValue((message.Stage, message.Number), out var access))
                {
                    await access.WaitAsync().WaitAsync(message.CancellationToken);
                }
            };
        }

        /// <summary>What is shown at this message. Then the training goes on.</summary>
        public async Task<TimeLeft?> GetAsync(long id, int stage, int number)
        {
            await held[(stage, number)].Reached;
            var left = (await host.GetTrainingAsync(id)).TimeLeft;
            held[(stage, number)].Release();
            return left;
        }
    }

    private sealed class Staying : IDecisionService, IEpisodeDecisions
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

        public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                [new ActorDecision(observations.Single().ActorId, ActorAction.Stay)]);
    }
}
