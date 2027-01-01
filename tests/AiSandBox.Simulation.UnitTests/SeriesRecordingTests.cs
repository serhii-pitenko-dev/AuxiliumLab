using System.Text.Json;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Which episodes of a series are recorded, the maximum, and the deletion of recordings.</summary>
[TestClass]
public sealed class SeriesRecordingTests
{
    private const long Seed = 42;

    [TestMethod]
    public async Task OnlyASeriesWithRecordingSettingsHasRecordings()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var without = await host.StartAsync(episodes: 150, Seed);
        var with = await host.StartAsync(episodes: 150, Seed + 1, recording: new RecordingSettings());
        await host.Store.UntilStateAsync(with, SeriesState.Completed);

        Assert.IsEmpty(host.Store.GetRecordings(without));
        Assert.HasCount(100, host.Store.GetRecordings(with));
        host.AssertResults(with, Enumerable.Range(1, 150));
        Assert.AreEqual((0, 100), ((await host.GetAsync(without)).Recordings, (await host.GetAsync(with)).Recordings));
        var none = await host.ListRecordingsAsync(without, 0, 10);
        Assert.AreEqual((0, null, null, 0), (none.Total, none.Maximum, none.Matching, none.Items.Count));
        Assert.IsFalse(
            host.Log.Entries.Any(entry => entry.Level > LogLevel.Debug && entry.Scope.ContainsKey("EpisodeNumber")));
    }

    [TestMethod]
    public async Task OnlyMatchingEpisodesAreRecordedWithTheirSteps()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var id = await host.StartAsync(
            episodes: 9, Seed, recording: new RecordingSettings { Outcome = EpisodeOutcome.TurnLimitReached, Maximum = 2 });
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        // Lost are 3, 6 and 9.
        var list = await host.ListRecordingsAsync(id, 1, 10);
        Assert.AreEqual((2, 2, 3), (list.Total, list.Maximum, list.Matching));
        var summary = Assert.ContainsSingle(list.Items);
        var recording = await host.GetRecordingAsync(id, summary.Episode);
        Assert.AreEqual(summary, recording.Summary);
        Assert.AreEqual(
            (EpisodeOutcome.TurnLimitReached, 1, 1, 0, 1),
            (summary.Outcome, summary.Turns, summary.Steps, summary.BlockedSteps, summary.ShortestPath));
        Assert.AreEqual("1 1 actor 1 Stay Stayed", TextWorld.Describe(Assert.ContainsSingle(recording.Steps)));
        await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => host.GetRecordingAsync(id, 1));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.GetRecordingAsync(99, 1));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.ListRecordingsAsync(99, 0, 1));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.GetResultsAsync(99));
    }

    /// <summary>The second episode has no diagonal step.</summary>
    [TestMethod]
    public async Task EveryActionIsSavedInVersion4AndReadAgain()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Plays = (key, step) => key.Number == 1
            ? EveryMove.Steps[step - 1].Action
            : step == 4 ? ActorAction.Up : ActorAction.Right;

        var id = await host.StartAsync(new StartSeriesCommand(
            new SeriesSettings { Episodes = 2, Map = null, MaxTurns = 100, ActorSpeed = 3 },
            Seed,
            Threads: 1,
            new RecordingSettings(),
            Map: TextWorld.Parse("...E/A...")));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        var saved = host.Store.GetRecordings(id);
        Assert.AreSequenceEqual([4, 4], saved.Select(recording => recording.FormatVersion));
        using var body = JsonDocument.Parse(saved[0].Body);
        Assert.AreSequenceEqual(
            EveryMove.Steps.Select(step => step.Name),
            body.RootElement.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("action").GetString()));
        var read = await host.GetRecordingAsync(id, 1);
        Assert.AreEqual(
            (EpisodeOutcome.ExitReached, EveryMove.Steps.Length, EveryMove.Blocked),
            (read.Summary.Outcome, read.Summary.Steps, read.Summary.BlockedSteps));
        Assert.AreSequenceEqual(
            EveryMove.Steps.Select(step =>
                $"{step.Action} {step.Result}{(step.Result == "moved" ? $" ({step.X}, {step.Y})" : "")}"),
            read.Steps.Select(step => $"{step.Action} {step.Result.ToString().ToLowerInvariant()}"
                + string.Concat(step.Changes.Select(change => $" ({change.Position.X}, {change.Position.Y})"))));
        Assert.AreSequenceEqual(
            [ActorAction.Right, ActorAction.Right, ActorAction.Right, ActorAction.Up],
            (await host.GetRecordingAsync(id, 2)).Steps.Select(step => step.Action));
    }

    [TestMethod]
    public async Task PlacesAreTakenInTheOrderInWhichEpisodesEnd()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 5, Seed, threads: 5, new RecordingSettings { Maximum = 2 });
        await host.Brain.UntilStartedAsync(5);

        var saved = 0;
        foreach (var number in new[] { 4, 2, 5, 1 })
        {
            host.Brain.Finish(new EpisodeKey(Seed, number));

            // The timer shows that the result has joined the waiting ones.
            await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
            host.Clock.Advance(SeriesRun.OutcomeLimit);
            saved++;
            await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == saved, $"{saved} results are saved");
        }

        host.Brain.Finish(new EpisodeKey(Seed, 3));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 2, 4);
        host.AssertResults(id, Enumerable.Range(1, 5));
    }

    [TestMethod]
    public async Task MaximumHoldsWhenEpisodesEndAtTheSameMoment()
    {
        for (var round = 0; round < 20; round++)
        {
            await using var host = new SeriesTestHost();
            await host.StartReadyWorkerAsync();
            host.Brain.Holds = _ => true;
            var id = await host.StartAsync(episodes: 8, Seed, threads: 8, new RecordingSettings { Maximum = 5 });
            await host.Brain.UntilStartedAsync(8);

            Parallel.For(1, 9, number => host.Brain.Finish(new EpisodeKey(Seed, number)));

            await host.Store.UntilStateAsync(id, SeriesState.Completed);
            Assert.HasCount(5, host.Store.GetRecordings(id));
            host.AssertResults(id, Enumerable.Range(1, 8));
        }
    }

    [TestMethod]
    public async Task ResumedSeriesRecordsUpToItsMaximum()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 3;
        var id = await host.StartAsync(episodes: 20, Seed, threads: 4, new RecordingSettings { Maximum = 5 });
        await host.Brain.UntilStartedAsync(7);
        await host.StopAsync(id);
        AssertRecorded(host, id, 1, 2, 3);

        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.HasCount(5, host.Store.GetRecordings(id));
        host.AssertResults(id, Enumerable.Range(1, 20));
    }

    /// <summary>A save that was lost, or was done and only reported as lost.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MaximumIsReachedAndNotExceededAfterALoss(bool saved)
    {
        // Every recording starts a save.
        await using var host = new SeriesTestHost(bufferBytes: 1);
        await host.StartReadyWorkerAsync();
        var second = host.Store.HoldSave(save => save.Results > 0 && host.Store.Saves.Any(before => before.Results > 0));
        var id = await host.StartAsync(episodes: 10, Seed, threads: 1, new RecordingSettings { Maximum = 3 });
        await second.Reached;

        var loss = new DatabaseLostException("planned");
        if (saved)
        {
            second.SaveThenFail(loss);
        }
        else
        {
            second.Fail(loss);
        }

        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);
        AssertRecorded(host, id, [.. Enumerable.Range(1, saved ? 2 : 1)]);
        host.AssertResults(id, Enumerable.Range(1, saved ? 2 : 1));

        await host.Clock.UntilTimerAsync(QueueWorker.IdleInterval);
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 1, 2, 3);
        host.AssertResults(id, Enumerable.Range(1, 10));
    }

    [TestMethod]
    public async Task RecorderKeepsNoStepsWithoutAFreePlace()
    {
        var places = new RecordingPlaces(1);
        var recorder = new EpisodeRecorder(places);
        var step = new EpisodeStep(1, 1, new ActorId(1), ActorAction.Stay, StepResult.Stayed, []);
        await recorder.OnStartedAsync(TextWorld.Parse("AE"));
        await recorder.OnStepAsync(step);
        Assert.AreEqual(1, recorder.KeptSteps);
        Assert.IsNotNull(recorder.Write());

        Assert.IsTrue(places.TryTake());
        Assert.IsFalse(places.TryTake());
        Assert.IsNull(recorder.Write());
        await recorder.OnStepAsync(step with { Number = 2 });

        Assert.AreEqual(0, recorder.KeptSteps);
        Assert.IsNull(recorder.Write());
    }

    [TestMethod]
    public async Task DeletionFreesThePlacesAndKeepsTheResults()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 2;
        var id = await host.StartAsync(episodes: 6, Seed, threads: 1, new RecordingSettings { Maximum = 2 });
        await host.Brain.UntilStartedAsync(3);
        await Assert.ThrowsExactlyAsync<SeriesStateException>(() => host.DeleteRecordingsAsync(id));
        await host.StopAsync(id);
        Assert.HasCount(2, host.Store.GetRecordings(id));

        host.Store.RejectsSave = save => save.RemovedRecordings > 0;
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => host.DeleteRecordingsAsync(id));
        host.Store.RejectsSave = _ => false;
        Assert.HasCount(2, host.Store.GetRecordings(id));
        Assert.IsEmpty(DeletionMessages(host));

        // The loss is over when the worker has looked at the queue again.
        await host.Log.UntilAsync(LogLevel.Warning, "The database is back");

        await host.DeleteRecordingsAsync(id);
        await host.DeleteRecordingsAsync(id);

        Assert.IsEmpty(host.Store.GetRecordings(id));
        host.AssertResults(id, [1, 2]);
        CollectionAssert.AreEqual(
            new[] { $"2 recordings of series {id} deleted", $"0 recordings of series {id} deleted" }, DeletionMessages(host));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.DeleteRecordingsAsync(99));

        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 3, 4);
        Assert.AreEqual(6, (await host.ListRecordingsAsync(id, 0, 1)).Matching);

        await host.CancelAsync(id);
        Assert.IsEmpty(host.Store.GetRecordings(id));
    }

    [TestMethod]
    public async Task DeletionOfOneFreesOnlyItsPlace()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 2;
        var id = await host.StartAsync(episodes: 6, Seed, threads: 1, new RecordingSettings { Maximum = 2 });
        await host.Brain.UntilStartedAsync(3);
        await Assert.ThrowsExactlyAsync<SeriesStateException>(() => host.DeleteRecordingAsync(id, 1));
        await host.StopAsync(id);
        AssertRecorded(host, id, 1, 2);

        await host.DeleteRecordingAsync(id, 1);

        AssertRecorded(host, id, 2);
        host.AssertResults(id, [1, 2]);
        await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => host.DeleteRecordingAsync(id, 1));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.DeleteRecordingAsync(99, 1));

        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 2, 3);
    }

    private static void AssertRecorded(SeriesTestHost host, long id, params int[] numbers) => CollectionAssert.AreEqual(
        numbers, host.Store.GetRecordings(id).Select(recording => recording.Number).ToArray());

    private static string[] DeletionMessages(SeriesTestHost host) =>
        [.. host.Log.Find(LogLevel.Information, "recordings of series").Select(entry => entry.Message)];
}
