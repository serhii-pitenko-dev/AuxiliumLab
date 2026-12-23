using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// A cancel that really runs at the same time as something else, so either of them can be first. Nothing hangs, the place is
/// free afterwards, and a live run that has come meanwhile is not touched.
/// </summary>
[TestClass]
public sealed class LiveRunCancelRaceTests
{
    private const int Rounds = 20;
    private const long Seed = 42;

    /// <summary>One turn of one step.</summary>
    private static readonly LiveRunSettings Small = new() { Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 };

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task Stop()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var brain = new HeldDecisionService();
            await using var host = new SeriesTestHost(decisions: brain);
            var id = host.StartLiveRun(Small, Seed);
            await brain.NextAsync(TestContext.CancellationToken);

            var (cancel, stop) = await RunTogetherAsync(
                round, () => host.CancelLiveRunAsync(id), () => host.StopLiveRunAsync(id));

            Assert.IsNull(cancel);

            // Stopped, or forgotten before the stop came. Never refused as one that has ended in another way.
            Assert.IsTrue(stop is null or LiveRunNotFoundException, $"{stop}");
            Assert.HasCount(1, host.Log.Find(LogLevel.Information, $"Live run {id} stopped after 0 steps"));
            await AssertPlaceIsFreeAsync(host, id);
        }
    }

    [TestMethod]
    public async Task NaturalEnd()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var brain = new HeldDecisionService();
            await using var host = new SeriesTestHost(decisions: brain);
            var id = host.StartLiveRun(Small, Seed);
            var last = await brain.NextAsync(TestContext.CancellationToken);

            var (cancel, _) = await RunTogetherAsync(
                round,
                () => host.CancelLiveRunAsync(id),
                () =>
                {
                    last.Give(ActorAction.Stay);
                    return Task.CompletedTask;
                });

            Assert.IsNull(cancel);

            // It has one end, whichever.
            Assert.HasCount(1, host.Log.Entries.Where(entry =>
                entry.Message.StartsWith($"Live run {id} stopped", StringComparison.Ordinal)
                || entry.Message.StartsWith($"Live run {id} completed", StringComparison.Ordinal)));
            await AssertPlaceIsFreeAsync(host, id);
        }
    }

    /// <summary>The new one is held back, so a cancel that has reached it would stop it.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true, DisplayName = "The time of the old one ends too")]
    public async Task NewStart(bool expires)
    {
        for (var round = 0; round < Rounds; round++)
        {
            await using var host = new SeriesTestHost();
            var id = host.StartLiveRun(Small, Seed);
            await host.UntilLiveRunEndedAsync(id);
            host.Brain.Holds = _ => true;
            var other = Guid.Empty;

            var (cancel, start) = await RunTogetherAsync(
                round,
                () => host.CancelLiveRunAsync(id),
                () =>
                {
                    other = host.StartLiveRun(Small, Seed + 1);
                    return Task.CompletedTask;
                },
                expires ? () => host.Clock.Advance(LiveRunKeeper.KeepTime) : null);

            Assert.IsNull(start);
            Assert.IsTrue(cancel is null or LiveRunNotFoundException, $"{cancel}");
            Assert.HasCount(cancel is null ? 1 : 0, host.Log.Find(LogLevel.Information, $"Live run {id} cancelled"));
            Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
            var current = host.GetCurrentLiveRun();
            Assert.AreEqual((other, LiveRunState.Running), (current?.Id, current?.State));

            // None of the old one, and a running one has none.
            await host.Clock.UntilNoTimerAsync();
            await host.Brain.UntilStartedAsync(2);
            host.Brain.Finish(new EpisodeKey(Seed + 1, 1));
            Assert.AreEqual(LiveRunState.Completed, (await host.UntilLiveRunEndedAsync(other)).State);
        }
    }

    [TestMethod]
    public async Task Expiry()
    {
        for (var round = 0; round < Rounds; round++)
        {
            await using var host = new SeriesTestHost();
            var id = host.StartLiveRun(Small, Seed);
            await host.UntilLiveRunEndedAsync(id);

            var (cancel, _) = await RunTogetherAsync(
                round,
                () => host.CancelLiveRunAsync(id),
                () =>
                {
                    host.Clock.Advance(LiveRunKeeper.KeepTime);
                    return Task.CompletedTask;
                });

            Assert.IsTrue(cancel is null or LiveRunNotFoundException, $"{cancel}");
            await AssertPlaceIsFreeAsync(host, id, isCancelled: cancel is null);
        }
    }

    /// <summary>A save that has begun gives a whole series, and one that is refused gives none.</summary>
    [TestMethod]
    public async Task Save()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var expected = new List<long>();
        for (var round = 0; round < Rounds; round++)
        {
            var id = host.StartLiveRun(Small, Seed + round);
            await host.UntilLiveRunEndedAsync(id);
            StartedSeries? saved = null;

            var (cancel, save) = await RunTogetherAsync(
                round, () => host.CancelLiveRunAsync(id), async () => saved = await host.SaveLiveRunAsync(id));

            Assert.IsNull(cancel);
            Assert.IsNull(host.GetCurrentLiveRun());
            if (saved is null)
            {
                Assert.IsInstanceOfType<LiveRunNotFoundException>(save);
            }
            else
            {
                expected.Add(saved.Id);
                await host.Store.UntilStateAsync(saved.Id, SeriesState.Completed);
                var series = await host.GetAsync(saved.Id);
                Assert.AreEqual((Seed + round, 1, 1), (series.Seed, series.Settings.Episodes, series.Recordings));
            }

            var list = await host.ListAsync(new SeriesFilter { Origin = SeriesOrigin.LiveRun });
            Assert.AreSequenceEqual(expected.AsEnumerable().Reverse(), list.Items.Select(series => series.Id));
        }
    }

    /// <summary>
    /// Runs them on threads of their own that begin together. Every round delays one of them, in turn and longer each
    /// time, so that both orders are met.
    /// </summary>
    /// <returns>Why the first two were refused, null for a success.</returns>
    private async Task<(Exception? First, Exception? Second)> RunTogetherAsync(
        int round, Func<Task> first, Func<Task> second, Action? third = null)
    {
        // Not a Barrier: the threads that wait at one wake up late, so the last to come would always be first.
        var missing = third is null ? 2 : 3;
        var delay = 10 << (round / 2);
        var runs = new[]
        {
            RunAsync(first, round % 2 == 0 ? delay : 0),
            RunAsync(second, round % 2 == 0 ? 0 : delay),
            third is null
                ? Task.FromResult<Exception?>(null)
                : RunAsync(
                    () =>
                    {
                        third();
                        return Task.CompletedTask;
                    },
                    delay / 2),
        };
        var refusals = await Task.WhenAll(runs).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);
        return (refusals[0], refusals[1]);

        // Long running: with a pool that is busy one could wait long until the other gets a thread.
        Task<Exception?> RunAsync(Func<Task> action, int spins) => Task.Factory.StartNew(
            async () =>
            {
                Interlocked.Decrement(ref missing);
                var wait = new SpinWait();
                while (Volatile.Read(ref missing) > 0)
                {
                    wait.SpinOnce(sleep1Threshold: -1);
                }

                Thread.SpinWait(spins);
                try
                {
                    await action();
                    return null;
                }
                catch (Exception refusal) when (refusal is LiveRunNotFoundException or LiveRunStateException)
                {
                    return refusal;
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default).Unwrap();
    }

    private static async Task AssertPlaceIsFreeAsync(SeriesTestHost host, Guid id, bool isCancelled = true)
    {
        Assert.IsNull(host.GetCurrentLiveRun());
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
        Assert.HasCount(isCancelled ? 1 : 0, host.Log.Find(LogLevel.Information, $"Live run {id} cancelled"));
        Assert.IsFalse(host.Log.Entries.Any(entry => entry.Level >= LogLevel.Warning));
        await host.Clock.UntilNoTimerAsync();
        Assert.AreNotEqual(id, host.StartLiveRun(Small, Seed + 1));
    }
}
