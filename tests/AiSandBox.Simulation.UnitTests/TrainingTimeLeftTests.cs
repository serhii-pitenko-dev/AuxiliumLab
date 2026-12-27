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
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 276 * 8, (276 + Episodes) * 8, 768, 3), await GetAsync(1, 8193));

        // 1,304 episodes, but the rollout is played to its end.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, Episodes * 8, 768, 3), await GetAsync(1, 10_432));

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
}
