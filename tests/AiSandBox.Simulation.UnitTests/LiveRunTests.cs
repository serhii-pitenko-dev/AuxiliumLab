using System.Diagnostics;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The one episode that is played in memory: its start, its end, its reads and how long it is kept.</summary>
[TestClass]
public sealed class LiveRunTests
{
    private const long Seed = 42;

    /// <summary>Two cells and one turn of one step: moves to the exit unless the brain is told otherwise.</summary>
    private static readonly LiveRunSettings Small = new() { Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 };

    /// <summary>With <see cref="Walk"/> it ends at the turn limit after several steps.</summary>
    private static readonly LiveRunSettings Large =
        new() { Map = new MapSettings { Width = 20, Height = 20 }, MaxTurns = 10, ActorSpeed = 3, EnemyAmount = EnemyAmount.Fixed(0) };

    private static readonly ActorAction[] Actions =
        [ActorAction.Up, ActorAction.Up, ActorAction.Stay, ActorAction.Down, ActorAction.Left];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task PlaysTheEpisodeOfTheDerivedSeed()
    {
        var expected = new RecordingListener();
        var step = 0;
        var result = await Episodes.RunAsync(
            new DelegateDecisionService(observation => new([new ActorDecision(observation.ActorId, Walk(++step))])),
            new EpisodeSetup
            {
                Seed = EpisodeSeed.Derive(Seed, 1), Map = Large.Map, MaxTurns = Large.MaxTurns, ActorSpeed = Large.ActorSpeed,
            },
            expected,
            TestContext.CancellationToken);
        await using var host = new SeriesTestHost();
        host.Brain.Plays = (_, number) => Walk(number);
        Assert.IsNull(host.GetCurrentLiveRun());

        var id = host.StartLiveRun(Large, Seed);
        var ended = await host.UntilLiveRunEndedAsync(id);

        Assert.AreEqual(
            new LiveRun
            {
                Id = id,
                State = LiveRunState.Completed,
                Settings = Large,
                Model = null,
                EnemyModel = null,
                Seed = Seed,
                Steps = result.Steps,
                AllSteps = result.Steps,
                Turns = result.Turns,
                Outcome = result.Outcome,
                CaughtBy = null,
                Failure = null,
            },
            ended);
        Assert.AreEqual(ended, host.GetCurrentLiveRun());
        var state = expected.InitialStates.Single();
        Assert.AreEqual(TextWorld.Describe(state), TextWorld.Describe(host.GetLiveRunState(id, 0).State));
        var page = host.GetLiveRunSteps(id);
        Assert.AreEqual((result.Steps, result.Steps), (page.Total, page.Items.Count));
        foreach (var (played, viewed) in expected.Steps.Zip(page.Items))
        {
            Assert.AreEqual(
                (played.Number, played.Turn, played.ActorId, played.Action, played.Result),
                (viewed.Number, viewed.Turn, viewed.ActorId, viewed.Action, viewed.Result));
            Assert.AreEqual(state.Objects.Single(item => item.Id == 1).Position, viewed.ActorPosition);
            state = TextWorld.Apply(state, played);
            Assert.AreEqual(TextWorld.Describe(state), TextWorld.Describe(host.GetLiveRunState(id, played.Number).State));
        }

        var missing = Assert.ThrowsExactly<StepNotPlayedException>(() => host.GetLiveRunState(id, result.Steps + 1));
        Assert.AreEqual(ErrorCodes.StepNotPlayed, missing.Code);
        Assert.AreEqual(0, host.Store.Saves.Count);
    }

    [TestMethod]
    public async Task SettingOutsideItsLimitsStartsNothing()
    {
        await using var host = new SeriesTestHost();

        Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => host.StartLiveRun(Small with { MaxTurns = 0 }, Seed));

        Assert.IsNull(host.GetCurrentLiveRun());
    }

    [TestMethod]
    public async Task OnlyAnEndedOneIsReplaced()
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        var first = host.StartLiveRun(Small, Seed);
        var decision = await brain.NextAsync(TestContext.CancellationToken);

        var refused = Assert.ThrowsExactly<LiveRunStateException>(() => host.StartLiveRun(Small, Seed + 1));
        Assert.AreEqual(ErrorCodes.LiveRunStateConflict, refused.Code);
        var current = host.GetCurrentLiveRun()!;
        Assert.AreEqual((first, LiveRunState.Running, 0, null), (current.Id, current.State, current.Steps, current.Turns));

        decision.Give(ActorAction.Stay);
        Assert.AreEqual(EpisodeOutcome.TurnLimitReached, (await host.UntilLiveRunEndedAsync(first)).Outcome);
        var second = host.StartLiveRun(Small, Seed + 1);

        Assert.AreNotEqual(first, second);
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(first));
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRunSteps(first));
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRunState(first, 0));
        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.StopLiveRunAsync(first));
        await Assert.ThrowsExactlyAsync<LiveRunNotFoundException>(() => host.SaveLiveRunAsync(first));
        Assert.AreEqual(second, host.GetCurrentLiveRun()!.Id);
    }

    [TestMethod]
    public async Task StartsAtTheSameTimeCreateOne()
    {
        for (var round = 0; round < 20; round++)
        {
            HeldEpisodeRunner? runner = null;
            await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atMap: true));
            using var start = new Barrier(2);
            var starts = Enumerable.Range(0, 2).Select(number => Task.Run(() =>
            {
                start.SignalAndWait();
                try
                {
                    return host.StartLiveRun(Small, Seed + number);
                }
                catch (LiveRunStateException)
                {
                    return (Guid?)null;
                }
            })).ToArray();

            var ids = await Task.WhenAll(starts).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);

            Assert.AreEqual(ids.Single(id => id is not null), host.GetCurrentLiveRun()!.Id);
            runner!.Release();
        }
    }

    [TestMethod]
    public async Task KeptForTenMinutesAfterTheLastRead()
    {
        await using var host = new SeriesTestHost();
        Func<Guid, object?>[] reads =
        [
            id => host.GetLiveRun(id),
            _ => host.GetCurrentLiveRun(),
            id => host.GetLiveRunSteps(id),
            id => host.GetLiveRunState(id, 0),
        ];
        var id = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(id);
        foreach (var read in reads)
        {
            host.Clock.Advance(LiveRunKeeper.KeepTime - TimeSpan.FromTicks(1));
            Assert.IsNotNull(read(id));
        }

        host.Clock.Advance(LiveRunKeeper.KeepTime);
        Assert.IsNull(host.GetCurrentLiveRun());
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
        await host.Clock.UntilNoTimerAsync();
    }

    /// <summary>Nobody asks: the timer alone frees the memory.</summary>
    [TestMethod]
    public async Task TimeCountsFromTheEnd()
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        var id = host.StartLiveRun(Small, Seed);
        var decision = await brain.NextAsync(TestContext.CancellationToken);
        host.Clock.Advance(TimeSpan.FromMinutes(20));
        decision.Give(ActorAction.Stay);
        await host.Clock.UntilTimerAsync(LiveRunKeeper.KeepTime);

        host.Clock.Advance(LiveRunKeeper.KeepTime - TimeSpan.FromTicks(1));
        Assert.AreEqual(LiveRunState.Completed, host.GetLiveRun(id).State);

        host.Clock.Advance(LiveRunKeeper.KeepTime);
        host.Clock.Advance(LiveRunKeeper.KeepTime);
        await host.Clock.UntilNoTimerAsync();
        Assert.ThrowsExactly<LiveRunNotFoundException>(() => host.GetLiveRun(id));
    }

    [TestMethod]
    [DataRow(false, ErrorCodes.Unexpected)]
    [DataRow(true, ErrorCodes.InvalidDecision)]
    public async Task FailureKeepsTheStepsBeforeIt(bool withCode, string code)
    {
        Exception exception = withCode ? new InvalidDecisionException("planned") : new InvalidOperationException("planned");
        await using var host = new SeriesTestHost();
        host.Brain.Plays = (_, number) => number == 7 ? throw exception : Walk(number);
        using var request = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();

        var id = host.StartLiveRun(Large, Seed);
        request.Stop();
        var ended = await host.UntilLiveRunEndedAsync(id);

        Assert.AreEqual((LiveRunState.Failed, 6, null), (ended.State, ended.Steps, ended.Outcome));
        Assert.AreEqual(new LiveRunFailure(code, 7, request.TraceId.ToHexString()), ended.Failure);
        Assert.AreSequenceEqual(Enumerable.Range(1, 6), host.GetLiveRunSteps(id).Items.Select(step => step.Number));
        Assert.IsNotNull(host.GetLiveRunState(id, 6));
        Assert.ThrowsExactly<StepNotPlayedException>(() => host.GetLiveRunState(id, 7));
        var error = host.Log.Entries.Single(entry => entry.Level == LogLevel.Error);
        Assert.AreSame(exception, error.Exception);
        Assert.Contains($"failed at step 7: seed {Seed}, settings {Large}", error.Message);
    }

    [TestMethod]
    public async Task FailureBeforeTheInitialStateHasNoMap()
    {
        await using var host = new SeriesTestHost(decisions: new FailingDecisionService());

        var id = host.StartLiveRun(Small, Seed);
        var ended = await host.UntilLiveRunEndedAsync(id);

        Assert.AreEqual((LiveRunState.Failed, 0, 0), (ended.State, ended.Steps, ended.Turns));
        Assert.AreEqual((ErrorCodes.Unexpected, 1), (ended.Failure!.Code, ended.Failure.Step));
        Assert.ThrowsExactly<StepNotPlayedException>(() => host.GetLiveRunState(id, 0));
        Assert.AreEqual(0, host.GetLiveRunSteps(id).Total);
    }

    /// <summary>A brain that cancels by itself is a failure, not a stop.</summary>
    [TestMethod]
    public async Task CancellationOfTheBrainIsAFailure()
    {
        await using var host = new SeriesTestHost();
        host.Brain.OnPlay = _ => throw new OperationCanceledException();

        var ended = await host.UntilLiveRunEndedAsync(host.StartLiveRun(Small, Seed));

        Assert.AreEqual((LiveRunState.Failed, 1), (ended.State, ended.Failure?.Step));
    }

    [TestMethod]
    public async Task StopKeepsThePlayedSteps()
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        var id = host.StartLiveRun(Large, Seed);
        (await brain.NextAsync(TestContext.CancellationToken)).Give(ActorAction.Stay);
        (await brain.NextAsync(TestContext.CancellationToken)).Give(ActorAction.Stay);
        var late = await brain.NextAsync(TestContext.CancellationToken);

        await host.StopLiveRunAsync(id);

        var ended = host.GetLiveRun(id);
        Assert.AreEqual(
            (LiveRunState.Stopped, 2, 2, null, null), (ended.State, ended.Steps, ended.Turns, ended.Outcome, ended.Failure));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, $"Live run {id} stopped after 2 steps"));
        await Assert.ThrowsExactlyAsync<LiveRunStateException>(() => host.StopLiveRunAsync(id));

        // The late answer of the brain is dropped.
        late.Give(ActorAction.Stay);
        Assert.AreEqual(2, host.GetLiveRunSteps(id).Total);
        Assert.IsFalse(host.Log.Entries.Any(entry => entry.Level >= LogLevel.Warning));
    }

    [TestMethod]
    public async Task StopAfterTheLastStepIsRefusedWhenTheEpisodeHasEnded()
    {
        HeldEpisodeRunner? runner = null;
        await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atEnd: true));
        var id = host.StartLiveRun(Small, Seed);
        await runner!.Reached;
        Assert.AreEqual((LiveRunState.Running, 1), (host.GetLiveRun(id).State, host.GetLiveRun(id).Steps));

        // One that goes away does not change what happens.
        using var gone = new CancellationTokenSource();
        var first = host.StopLiveRunAsync(id, gone.Token);
        var second = host.StopLiveRunAsync(id);
        await gone.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        // The lock is free while a stop waits.
        Assert.AreEqual(LiveRunState.Running, host.GetLiveRun(id).State);
        Assert.IsFalse(second.IsCompleted);
        runner.Release();

        await Assert.ThrowsExactlyAsync<LiveRunStateException>(() => second);
        Assert.AreEqual(
            (LiveRunState.Completed, EpisodeOutcome.ExitReached), (host.GetLiveRun(id).State, host.GetLiveRun(id).Outcome));
    }

    [TestMethod]
    public async Task StopWhileTheMapIsMadeLeavesNoMap()
    {
        HeldEpisodeRunner? runner = null;
        await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atMap: true));
        var id = host.StartLiveRun(Small, Seed);
        await runner!.Reached;
        Assert.ThrowsExactly<StepNotPlayedException>(() => host.GetLiveRunState(id, 0));
        Assert.AreEqual(0, host.GetLiveRunSteps(id).Total);

        var stop = host.StopLiveRunAsync(id);
        Assert.IsFalse(stop.IsCompleted);
        runner.Release();
        await stop;

        Assert.AreEqual((LiveRunState.Stopped, 0), (host.GetLiveRun(id).State, host.GetLiveRun(id).Steps));
        Assert.ThrowsExactly<StepNotPlayedException>(() => host.GetLiveRunState(id, 0));
    }

    [TestMethod]
    public async Task ShutdownWaitsForTheEndAndAllowsNoOtherOne()
    {
        HeldEpisodeRunner? runner = null;
        await using var host = new SeriesTestHost(wrapRunner: real => runner = new HeldEpisodeRunner(real, atMap: true));
        host.StartLiveRun(Small, Seed);
        await runner!.Reached;

        var shutdown = host.ShutDownLiveRunAsync();
        Assert.IsFalse(shutdown.IsCompleted);
        runner.Release();
        await shutdown;

        Assert.AreEqual(LiveRunState.Stopped, host.GetCurrentLiveRun()!.State);
        Assert.ThrowsExactly<ObjectDisposedException>(() => host.StartLiveRun(Small, Seed));
        await host.ShutDownLiveRunAsync();
    }

    [TestMethod]
    public async Task SavedOneIsASeriesWithTheSameEpisode()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Plays = (_, number) => Walk(number);
        var id = host.StartLiveRun(Large, Seed);
        await host.UntilLiveRunEndedAsync(id);

        var saved = await Task.WhenAll(host.SaveLiveRunAsync(id), host.SaveLiveRunAsync(id));

        var first = saved.Single(answer => answer.Created);
        Assert.AreEqual((first.Id, Seed), (saved.Single(answer => !answer.Created).Id, first.Seed));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, $"Live run {id} saved as series {first.Id}"));
        await host.Store.UntilStateAsync(first.Id, SeriesState.Completed);
        var series = await host.GetAsync(first.Id);
        Assert.AreEqual(
            new SeriesSettings { Episodes = 1, Map = Large.Map, MaxTurns = Large.MaxTurns, ActorSpeed = Large.ActorSpeed, EnemyAmount = Large.EnemyAmount },
            series.Settings);
        Assert.AreEqual((new RecordingSettings { Maximum = 1, WithProbabilities = true }, 1), (series.Recording, series.Recordings));
        var (seen, recorded) = (host.GetLiveRunSteps(id), await host.GetRecordingStepsAsync(first.Id, 1));
        Assert.AreEqual(seen.Total, recorded.Total);
        Assert.AreSequenceEqual(seen.Items.Select(Describe), recorded.Items.Select(Describe));

        await host.CancelAsync(first.Id);
        var again = await host.SaveLiveRunAsync(id);
        Assert.IsTrue(again.Created);
        Assert.AreNotEqual(first.Id, again.Id);
    }

    [TestMethod]
    public async Task NewLiveRunDuringASaveChangesNothingInIt()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var id = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(id);
        var held = host.Store.HoldSave(save => save.Series.Count > 0);

        var save = host.SaveLiveRunAsync(id);
        await held.Reached;
        await host.UntilLiveRunEndedAsync(host.StartLiveRun(Small with { MaxTurns = 2 }, Seed + 1));
        held.Release();

        var series = await host.GetAsync((await save).Id);
        Assert.AreEqual((Seed, Small.MaxTurns), (series.Seed, series.Settings.MaxTurns));
    }

    [TestMethod]
    public async Task SaveBeforeTheWorkerIsReadyCanBeRepeated()
    {
        await using var host = new SeriesTestHost();
        var id = host.StartLiveRun(Small, Seed);
        await host.UntilLiveRunEndedAsync(id);

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.SaveLiveRunAsync(id));
        Assert.IsEmpty(host.Store.Saves);
        host.StartWorker();
        await host.Clock.UntilTimerAsync(QueueWorker.IdleInterval);

        Assert.IsTrue((await host.SaveLiveRunAsync(id)).Created);
    }

    [TestMethod]
    [DataRow(LiveRunState.Running)]
    [DataRow(LiveRunState.Stopped)]
    [DataRow(LiveRunState.Failed)]
    public async Task OnlyACompletedOneIsSaved(LiveRunState state)
    {
        var brain = new HeldDecisionService();
        await using var host = new SeriesTestHost(decisions: brain);
        await host.StartReadyWorkerAsync();
        var id = host.StartLiveRun(Small, Seed);
        var decision = await brain.NextAsync(TestContext.CancellationToken);
        if (state == LiveRunState.Stopped)
        {
            await host.StopLiveRunAsync(id);
        }
        else if (state == LiveRunState.Failed)
        {
            decision.Give((ActorAction)99);
            await host.UntilLiveRunEndedAsync(id);
        }

        Assert.AreEqual(state, host.GetLiveRun(id).State);
        await Assert.ThrowsExactlyAsync<LiveRunStateException>(() => host.SaveLiveRunAsync(id));

        Assert.IsFalse(host.Store.Saves.Any(save => save.Series.Count > 0));
    }

    [TestMethod]
    public async Task EveryLineHasTheIdOfItsLiveRun()
    {
        await using var host = new SeriesTestHost();
        foreach (var seed in new[] { Seed, Seed + 1 })
        {
            var before = host.Log.Entries.Count;
            var id = host.StartLiveRun(Small, seed);
            await host.UntilLiveRunEndedAsync(id);

            var lines = host.Log.Entries.Skip(before).ToArray();
            Assert.IsTrue(lines.All(line => Equals(line.Scope.GetValueOrDefault("LiveRunId"), id)));
            Assert.ContainsSingle(lines.Where(line => line.Message.StartsWith("Step 1 ", StringComparison.Ordinal)));
            Assert.AreSequenceEqual(
                [
                    $"Live run {id} started: settings {Small with { EnemyAmount = EnemyAmount.Fixed(0) }}, seed {seed}",
                    $"Live run {id} completed: ExitReached, 1 turns, 1 steps, 1 of all actors",
                ],
                lines.Where(line => line.Level == LogLevel.Information).Select(line => line.Message));
        }
    }

    /// <summary>The scope of a live run ends with it, however it ends.</summary>
    [TestMethod]
    public async Task LinesOfAFailedAndOfAStoppedOneHaveTheirId()
    {
        await using var host = new SeriesTestHost();
        host.Brain.Plays = (_, number) => number == 3 ? throw new InvalidOperationException("planned") : Walk(number);
        var failed = host.StartLiveRun(Large, Seed);
        await host.UntilLiveRunEndedAsync(failed);
        var middle = host.Log.Entries.Count;
        host.Brain.Plays = (_, _) => throw new OperationCanceledException();
        var second = host.StartLiveRun(Large, Seed);
        await host.UntilLiveRunEndedAsync(second);

        var lines = host.Log.Entries.ToArray();
        Assert.IsTrue(lines[..middle].All(line => Equals(line.Scope.GetValueOrDefault("LiveRunId"), failed)));
        Assert.IsTrue(lines[middle..].All(line => Equals(line.Scope.GetValueOrDefault("LiveRunId"), second)));
        Assert.AreSequenceEqual(
            [$"Live run {failed} failed at step 3", $"Live run {second} failed at step 1"],
            lines.Where(line => line.Level == LogLevel.Error).Select(line => line.Message.Split(':')[0]));

        var brain = new HeldDecisionService();
        await using var other = new SeriesTestHost(decisions: brain);
        var stopped = other.StartLiveRun(Large, Seed);
        (await brain.NextAsync(TestContext.CancellationToken)).Give(ActorAction.Stay);
        await brain.NextAsync(TestContext.CancellationToken);
        await other.StopLiveRunAsync(stopped);

        Assert.IsTrue(other.Log.Entries.All(line => Equals(line.Scope.GetValueOrDefault("LiveRunId"), stopped)));
        Assert.HasCount(1, other.Log.Find(LogLevel.Information, $"Live run {stopped} stopped after 1 steps"));
    }

    [TestMethod]
    [DataRow(null, 4, 4, DisplayName = "The default of 12 is too much for this computer")]
    [DataRow("3", 4, 3)]
    [DataRow("0", 4, 1)]
    [DataRow("many", 16, 12)]
    public async Task DefaultThreadsAreWithinTheLimits(string? configured, int processors, int expected)
    {
        await using var host = new SeriesTestHost(processors);
        host.Settings["Series:Threads"] = configured;

        Assert.AreEqual(expected, host.GetDefaultThreads());
    }

    private static ActorAction Walk(int step) => Actions[(step - 1) % Actions.Length];

    /// <summary>A list has no equality of its own.</summary>
    private static string Describe(ViewedStep step) =>
        $"{step with { Changes = [] }} {string.Join(' ', step.Changes)}";

    private sealed class FailingDecisionService : IDecisionService
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => throw new InvalidOperationException("planned");
    }
}
