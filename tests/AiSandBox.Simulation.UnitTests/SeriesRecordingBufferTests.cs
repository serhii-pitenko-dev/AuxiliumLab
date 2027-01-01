using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The limit for the bytes of waiting recordings, lowered. The clock never moves, so only the bytes can start a save
/// before the series ends.
/// </summary>
[TestClass]
public sealed class SeriesRecordingBufferTests
{
    private const long Seed = 42;

    /// <summary>Every recording is above it.</summary>
    private const long Tiny = 1;

    [TestMethod]
    public async Task BatchEndsWithTheResultThatReachesTheLimit()
    {
        // Two recordings of won episodes reach it. 3 and 6 are lost: they wait without a recording and count nothing.
        var one = RecordingFormat.WriteRecording(
            TextWorld.Parse("AE"),
            [new(1, 1, new ActorId(1), ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(1, 0))])]).Length;
        await using var host = new SeriesTestHost(bufferBytes: one + 1);
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 5;

        var id = await host.StartAsync(
            episodes: 6, Seed, threads: 1, new RecordingSettings { Outcome = EpisodeOutcome.ExitReached });
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 5, "two batches are saved");

        CollectionAssert.AreEqual(
            new[] { (2, 2), (3, 2) },
            host.Store.Saves.Where(save => save.Results > 0).Select(save => (save.Results, save.Recordings)).ToArray());
        await host.Brain.UntilStartedAsync(6);
        host.Brain.Finish(new EpisodeKey(Seed, 6));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        Assert.HasCount(4, host.Store.GetRecordings(id));
    }

    [TestMethod]
    [DataRow(1, DisplayName = "One recording above the limit")]
    [DataRow(4, DisplayName = "Several cross it together, and every thread waits")]
    public async Task NoEpisodeStartsWhileAFullBatchWaitsAndAllGoOnAfterTheSave(int threads)
    {
        await using var host = new SeriesTestHost(bufferBytes: Tiny);
        await host.StartReadyWorkerAsync();
        var (id, heldSave) = await PauseAsync(host, threads);

        host.Brain.Holds = _ => false;
        heldSave.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, Enumerable.Range(1, 20));
        Assert.HasCount(20, host.Store.GetRecordings(id));
        Assert.HasCount(20, host.Brain.Started);
        Assert.AreEqual(1, host.Store.Saves.Max(save => save.Recordings));
    }

    /// <summary>With several threads more than one batch is left, so the last transaction is not the only save.</summary>
    [TestMethod]
    [DataRow("stop", 1)]
    [DataRow("stop", 4)]
    [DataRow("cancel", 4)]
    [DataRow("shutdown", 1)]
    [DataRow("shutdown", 4)]
    public async Task RequestDuringThePauseEndsTheRun(string request, int threads)
    {
        CountingRunner? runner = null;
        await using var host = new SeriesTestHost(bufferBytes: Tiny, wrapRunner: real => runner = new CountingRunner(real));
        await host.StartReadyWorkerAsync();
        var (id, heldSave) = await PauseAsync(host, threads);

        // An episode whose brain has answered, but that has not ended yet, would be cancelled by the request.
        await runner!.UntilEndedAsync(threads + 1);

        if (request == "shutdown")
        {
            await host.RequestShutdownAsync();
            heldSave.Release();
            await host.StopWorkerAsync();
        }
        else
        {
            var command = request == "stop" ? host.StopAsync(id) : host.CancelAsync(id);
            Assert.IsFalse(command.IsCompleted);
            heldSave.Release();
            await command;
        }

        Assert.HasCount(threads + 1, host.Brain.Started);
        if (request == "cancel")
        {
            Assert.IsNull(host.Store.Find(id));
            Assert.IsEmpty(host.Store.GetRecordings(id));
            return;
        }

        Assert.AreEqual(request == "stop" ? SeriesState.Stopped : SeriesState.Running, host.Store.Find(id)!.State);
        host.AssertResults(id, Enumerable.Range(1, threads + 1));
        Assert.HasCount(threads + 1, host.Store.GetRecordings(id));
        Assert.AreEqual(1, host.Store.Saves.Max(save => save.Recordings));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    public async Task LossDuringThePauseEndsTheRunAndAResumeCompletesIt(int threads)
    {
        await using var host = new SeriesTestHost(bufferBytes: Tiny);
        await host.StartReadyWorkerAsync();
        var (id, heldSave) = await PauseAsync(host, threads);

        heldSave.Fail(new DatabaseLostException("planned"));
        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);
        Assert.IsEmpty(host.Store.GetResults(id));
        Assert.IsEmpty(host.Store.GetRecordings(id));
        Assert.HasCount(threads + 1, host.Brain.Started);

        await host.Clock.UntilTimerAsync(QueueWorker.IdleInterval);
        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, Enumerable.Range(1, 20));
        Assert.HasCount(20, host.Store.GetRecordings(id));
    }

    /// <summary>
    /// The save of the first result is held back, and one more episode per thread has ended, each with a recording above
    /// the limit. Then every thread waits.
    /// </summary>
    private static async Task<(long Id, HeldAccess HeldSave)> PauseAsync(SeriesTestHost host, int threads)
    {
        host.Brain.Holds = _ => true;
        var heldSave = host.Store.HoldSave(save => save.Results > 0);
        var id = await host.StartAsync(episodes: 20, Seed, threads, new RecordingSettings());
        await host.Brain.UntilStartedAsync(threads);
        host.Brain.Finish(new EpisodeKey(Seed, 1));
        await heldSave.Reached;
        await host.Brain.UntilStartedAsync(threads + 1);
        for (var number = 2; number <= threads + 1; number++)
        {
            host.Brain.Finish(new EpisodeKey(Seed, number));
        }

        // Every thread gets many chances to start one more.
        for (var chance = 0; chance < 20_000; chance++)
        {
            await Task.Yield();
        }

        Assert.HasCount(threads + 1, host.Brain.Started);
        return (id, heldSave);
    }

    /// <summary>Counts the episodes that have ended. After that a stop or a shutdown does not lose their results.</summary>
    private sealed class CountingRunner(IEpisodeRunner real) : IEpisodeRunner
    {
        private readonly StateWatch watch = new();
        private int ended;

        public Task UntilEndedAsync(int count) =>
            watch.UntilAsync(() => Volatile.Read(ref ended) >= count, $"{count} episodes have ended");

        public async Task<EpisodeResult> RunAsync(
            EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken)
        {
            var result = await real.RunAsync(setup, listener, cancellationToken);
            Interlocked.Increment(ref ended);
            watch.Pulse();
            return result;
        }
    }
}
