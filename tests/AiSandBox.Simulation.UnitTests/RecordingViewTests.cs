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

        await DeleteAsync(host, id, cancel);
        held.Release();

        await AssertGoneAsync(() => read, cancel);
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
