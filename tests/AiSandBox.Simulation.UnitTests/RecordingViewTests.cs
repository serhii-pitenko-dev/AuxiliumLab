using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Steps and states of a saved recording, from memory, and the two commands that delete it.</summary>
[TestClass]
public sealed class RecordingViewTests
{
    private const long Seed = 42;

    [TestMethod]
    public async Task StepsAndStatesAreThoseOfTheRecordingAndAreReadOnce()
    {
        await using var host = new SeriesTestHost();
        var id = await RecordAsync(host);
        var recording = await host.GetRecordingAsync(id, 1);
        var reads = host.Store.RecordingReads;

        // In memory, so the database is needed only for the first one.
        var state = (await host.GetRecordingStateAsync(id, 1, 0)).State;
        host.Store.Available = false;
        Assert.AreEqual(TextWorld.Describe(recording.InitialState), TextWorld.Describe(state));
        var page = await host.GetRecordingStepsAsync(id, 1);
        Assert.AreEqual(recording.Steps.Count, page.Total);
        for (var number = 1; number <= page.Total; number++)
        {
            var (saved, viewed) = (recording.Steps[number - 1], page.Items[number - 1]);
            Assert.AreEqual(
                (saved.Number, saved.Turn, saved.ActorId, saved.Action, saved.Result),
                (viewed.Number, viewed.Turn, viewed.ActorId, viewed.Action, viewed.Result));
            Assert.AreEqual(state.Objects.Single(item => item.Id == 1).Position, viewed.ActorPosition);
            state = TextWorld.Apply(state, saved);
            Assert.AreEqual(
                TextWorld.Describe(state), TextWorld.Describe((await host.GetRecordingStateAsync(id, 1, number)).State));
        }

        var missing = await Assert.ThrowsExactlyAsync<RecordingStepNotFoundException>(
            () => host.GetRecordingStateAsync(id, 1, page.Total + 1));
        Assert.AreEqual(ErrorCodes.RecordingStepNotFound, missing.Code);
        Assert.AreEqual(reads + 1, host.Store.RecordingReads);

        host.Clock.Advance(RecordingKeeper.KeepTime);
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.GetRecordingStepsAsync(id, 1));
    }

    /// <summary>
    /// Two series on the same map, so only the radius of the series tells their recordings apart: when they are viewed in
    /// turn, without the database, and when they are read again.
    /// </summary>
    [TestMethod]
    public async Task RecordingIsViewedWithTheVisionOfItsSeries()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Plays = (_, _) => ActorAction.Right;
        var limited = await RecordAsync(visionRadius: 2, seed: 1);
        var whole = await RecordAsync(EpisodeLimits.WholeMapVision, seed: 2);
        for (var turn = 0; turn < 3; turn++)
        {
            await AssertViewAsync(limited, "0-2", "0-3", "0-4", "1-5", "2-6");
            await AssertViewAsync(whole, null, null, null, null, null);
        }

        var reads = host.Store.RecordingReads;
        await AssertViewAsync(limited, "0-2", "0-3", "0-4", "1-5", "2-6");
        Assert.AreEqual(reads + 1, host.Store.RecordingReads);
        host.Store.Available = false;
        await AssertViewAsync(limited, "0-2", "0-3", "0-4", "1-5", "2-6");
        host.Store.Available = true;
        Assert.AreEqual(reads + 1, host.Store.RecordingReads);

        host.Clock.Advance(RecordingKeeper.KeepTime);
        await AssertViewAsync(limited, "0-2", "0-3", "0-4", "1-5", "2-6");
        Assert.AreEqual(reads + 2, host.Store.RecordingReads);

        async Task<long> RecordAsync(int visionRadius, long seed)
        {
            var id = await host.StartAsync(new StartSeriesCommand(
                new SeriesSettings { Episodes = 1, Map = null, MaxTurns = 2, ActorSpeed = 2, VisionRadius = visionRadius },
                seed,
                Threads: null,
                new RecordingSettings(),
                Map: TextWorld.Parse("A.....E")));
            await host.Store.UntilStateAsync(id, SeriesState.Completed);
            return id;
        }

        // What is seen at the start and after each of the four steps.
        async Task AssertViewAsync(long id, params string?[] expected)
        {
            var steps = await host.GetRecordingStepsAsync(id, 1);
            Assert.AreSequenceEqual(expected[1..], steps.Items.Select(step => Describe(step.Visible)));
            for (var step = 0; step < expected.Length; step++)
            {
                Assert.AreEqual(expected[step], Describe((await host.GetRecordingStateAsync(id, 1, step)).Visible));
            }
        }

        static string? Describe(IReadOnlyList<CellRun>? visible) => visible is null ? null : $"{visible.Single().From}-{visible.Single().To}";
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Its recordings are deleted")]
    [DataRow(true, DisplayName = "The series is cancelled")]
    public async Task DeletedRecordingIsGoneAtOnce(bool cancel)
    {
        await using var host = new SeriesTestHost();
        var id = await RecordAsync(host);
        await host.GetRecordingStepsAsync(id, 1);

        await DeleteAsync(host, id, cancel);

        await AssertGoneAsync(() => host.GetRecordingStepsAsync(id, 1), cancel);
        await AssertGoneAsync(() => host.GetRecordingStateAsync(id, 1, 0), cancel);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Its recordings are deleted")]
    [DataRow(true, DisplayName = "The series is cancelled")]
    public async Task RecordingDeletedWhileItIsReadIsGone(bool cancel)
    {
        await using var host = new SeriesTestHost();
        var id = await RecordAsync(host);
        var held = host.Store.HoldRecordingRead();
        var read = host.GetRecordingStepsAsync(id, 1);
        await held.Reached;
        var state = host.GetRecordingStateAsync(id, 1, 0);

        await DeleteAsync(host, id, cancel);
        held.Release();

        await AssertGoneAsync(() => read, cancel);
        await AssertGoneAsync(() => state, cancel);
        await AssertGoneAsync(() => host.GetRecordingStateAsync(id, 1, 0), cancel);
    }

    /// <summary>The deletion was done, but the program only knows that the database was lost.</summary>
    [TestMethod]
    [DataRow(false, DisplayName = "Its recordings are deleted")]
    [DataRow(true, DisplayName = "The series is cancelled")]
    public async Task RecordingIsReadAgainAfterADeletionWithAnUnknownOutcome(bool cancel)
    {
        await using var host = new SeriesTestHost();
        var id = await RecordAsync(host);
        await host.GetRecordingStepsAsync(id, 1);
        var deletion = host.Store.HoldSave(save => save.RemovedRecordings + save.Removed.Count > 0);

        var delete = DeleteAsync(host, id, cancel);
        await deletion.Reached;
        deletion.SaveThenFail(new DatabaseLostException("planned"));
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => delete);

        await AssertGoneAsync(() => host.GetRecordingStepsAsync(id, 1), cancel);
    }

    /// <summary>A completed series with a recording of its only episode, which has several steps.</summary>
    private static async Task<long> RecordAsync(SeriesTestHost host)
    {
        await host.StartReadyWorkerAsync();
        ActorAction[] actions = [ActorAction.Up, ActorAction.Up, ActorAction.Stay, ActorAction.Down, ActorAction.Left];
        host.Brain.Plays = (_, step) => actions[(step - 1) % actions.Length];
        var id = await host.StartAsync(new StartSeriesCommand(
            new SeriesSettings { Episodes = 1, Map = new MapSettings { Width = 20, Height = 20 }, MaxTurns = 10, ActorSpeed = 3 },
            Seed,
            Threads: null,
            new RecordingSettings()));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        return id;
    }

    private static Task DeleteAsync(SeriesTestHost host, long id, bool cancel) =>
        cancel ? host.CancelAsync(id) : host.DeleteRecordingsAsync(id);

    private static async Task AssertGoneAsync(Func<Task> read, bool cancelled)
    {
        if (cancelled)
        {
            await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(read);
        }
        else
        {
            await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(read);
        }
    }
}
