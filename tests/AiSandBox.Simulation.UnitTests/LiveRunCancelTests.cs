using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>A live run that is cancelled is forgotten, whatever happens at the same time.</summary>
[TestClass]
public sealed class LiveRunCancelTests
{
    private const long Seed = 42;

    private static readonly LiveRunSettings Small = new() { Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 };

    private static readonly LiveRunSettings Large = new() { MaxTurns = 10, ActorSpeed = 3 };

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task RunningOneIsEndedAndForgotten()
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        var id = host.StartLiveRun(Large, Seed);
        (await brain.NextAsync(TestContext.CancellationToken)).Give(ActorAction.Stay);
        var late = await brain.NextAsync(TestContext.CancellationToken);

        await host.CancelLiveRunAsync(id);

        await AssertForgottenAsync(host, id);
        await host.Clock.UntilNoTimerAsync();
        late.Give(ActorAction.Stay);
        Assert.IsNull(host.GetCurrentLiveRun());
        Assert.IsFalse(host.Log.Entries.Any(entry => entry.Level >= LogLevel.Warning));
        Assert.AreNotEqual(id, host.StartLiveRun(Small, Seed));
    }

    [TestMethod]
    [DataRow(LiveRunState.Completed)]
    [DataRow(LiveRunState.Stopped)]
    [DataRow(LiveRunState.Failed)]
    public async Task EndedOneIsForgottenAtOnce(LiveRunState state)
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        var id = host.StartLiveRun(Small, Seed);
        var decision = await brain.NextAsync(TestContext.CancellationToken);
        if (state == LiveRunState.Stopped)
        {
            await host.StopLiveRunAsync(id);
        }
        else
        {
            decision.Give(state == LiveRunState.Completed ? ActorAction.Stay : (ActorAction)99);
        }

        Assert.AreEqual(state, (await host.UntilLiveRunEndedAsync(id)).State);

        await host.CancelLiveRunAsync(id);

        await AssertForgottenAsync(host, id);
        await host.Clock.UntilNoTimerAsync();
        Assert.AreNotEqual(id, host.StartLiveRun(Small, Seed));
    }

    [TestMethod]
    public async Task UnknownOneIsNotFoundAndChangesNothing()
    {
        await using var host = new SeriesTestHost();
        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.CancelLiveRunAsync(Guid.Empty));
        var first = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(first);
        var second = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(second);

        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.CancelLiveRunAsync(first));

        Assert.AreEqual(second, host.GetCurrentLiveRun()?.Id);
        host.Clock.Advance(LiveRunKeeper.KeepTime);
        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.CancelLiveRunAsync(second));
        Assert.IsEmpty(host.Log.Find(LogLevel.Information, "cancelled"));
    }

    /// <summary>Until its end it counts as running. A request that goes away does not bring it back.</summary>
    [TestMethod]
    public async Task IsForgottenAlsoWhenTheRequestWasGivenUp()
    {
        HeldEpisodeRunner? runner = null;
        await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atMap: true));
        var id = host.StartLiveRun(Small, Seed);
        await runner!.Reached;
        using var gone = new CancellationTokenSource();

        var cancel = host.CancelLiveRunAsync(id, gone.Token);
        Assert.IsFalse(cancel.IsCompleted);
        await gone.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancel);

        Assert.AreEqual((id, LiveRunState.Running), (host.GetCurrentLiveRun()!.Id, host.GetLiveRun(id).State));
        Assert.ThrowsExactly<LiveRunStateException>(() => host.StartLiveRun(Small, Seed));
        await Assert.ThrowsExactlyAsync<LiveRunStateException>(() => host.SaveLiveRunAsync(id));
        runner.Release();

        await host.Log.UntilAsync(LogLevel.Information, $"Live run {id} cancelled");
        await AssertForgottenAsync(host, id);
        await host.Clock.UntilNoTimerAsync();
    }

    /// <summary>The stop answers as without the cancel, and a second cancel as the first one.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task StopAtTheSameTimeAnswersAsBefore(bool stopIsFirst, bool lastStepIsPlayed)
    {
        HeldEpisodeRunner? runner = null;
        await using var host = new SeriesTestHost(
            wrapRunner: real => runner = new HeldEpisodeRunner(real, atMap: !lastStepIsPlayed, atEnd: lastStepIsPlayed));
        var id = host.StartLiveRun(Small, Seed);
        await runner!.Reached;

        var early = stopIsFirst ? host.StopLiveRunAsync(id) : null;
        Task[] cancels = [host.CancelLiveRunAsync(id), host.CancelLiveRunAsync(id)];
        var stop = early ?? host.StopLiveRunAsync(id);
        runner.Release();

        await Task.WhenAll(cancels);
        if (lastStepIsPlayed)
        {
            await Assert.ThrowsExactlyAsync<LiveRunStateException>(() => stop);
        }
        else
        {
            await stop;
        }

        await AssertForgottenAsync(host, id);
    }

    /// <summary>However the two meet, the live run is gone, no timer is left, and another one is not touched.</summary>
    [TestMethod]
    public async Task EndAndStartAtTheSameTimeLeaveNothingOfIt()
    {
        for (var round = 0; round < 20; round++)
        {
            HeldEpisodeRunner? runner = null;
            await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atEnd: true));
            var id = host.StartLiveRun(Small, Seed);
            await runner!.Reached;
            using var together = new Barrier(3);

            var end = Task.Run(() =>
            {
                together.SignalAndWait();
                runner.Release();
            });
            var cancel = Task.Run(() =>
            {
                together.SignalAndWait();
                return host.CancelLiveRunAsync(id);
            });
            var start = Task.Run(() =>
            {
                together.SignalAndWait();
                while (true)
                {
                    try
                    {
                        return host.StartLiveRun(Small, Seed + 1);
                    }
                    catch (LiveRunStateException)
                    {
                        // Not ended yet.
                        Thread.Yield();
                    }
                }
            });
            await end.WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);
            var other = await start.WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);
            var isReplaced = false;
            try
            {
                await cancel;
            }
            catch (LiveRunNotFoundException)
            {
                // It ended and was replaced before the cancel came.
                isReplaced = true;
            }

            Assert.AreEqual(LiveRunState.Completed, (await host.UntilLiveRunEndedAsync(other)).State);
            Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
            Assert.HasCount(isReplaced ? 0 : 1, host.Log.Find(LogLevel.Information, $"Live run {id} cancelled"));
            await host.CancelLiveRunAsync(other);
            await host.Clock.UntilNoTimerAsync();
        }
    }

    [TestMethod]
    public async Task SeriesThatWasSavedFromItStays()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var id = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(id);
        var saved = await host.SaveLiveRunAsync(id);

        await host.CancelLiveRunAsync(id);

        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.SaveLiveRunAsync(id));
        await host.Store.UntilStateAsync(saved.Id, SeriesState.Completed);
        Assert.AreEqual(1, (await host.GetAsync(saved.Id)).Recordings);
    }

    private static async Task AssertForgottenAsync(SeriesTestHost host, Guid id)
    {
        Assert.IsNull(host.GetCurrentLiveRun());
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRunSteps(id));
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRunState(id, 0));
        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.CancelLiveRunAsync(id));
        var line = host.Log.Entries.Single(entry => entry.Message == $"Live run {id} cancelled");
        Assert.AreEqual((LogLevel.Information, id), (line.Level, line.Scope.GetValueOrDefault("LiveRunId")));
    }
}
