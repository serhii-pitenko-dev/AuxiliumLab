using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The limit for an answer, and what a loss says about the save.</summary>
[TestClass]
public sealed class SeriesDatabaseTests
{
    private readonly TestClock clock;
    private readonly InMemorySeriesStore store;
    private readonly SeriesDatabase database;

    public SeriesDatabaseTests()
    {
        var watch = new StateWatch();
        clock = new TestClock(watch);
        store = new InMemorySeriesStore(watch);
        database = new SeriesDatabase(store, clock);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReadWithoutAnAnswerIsGivenUp(bool cancelled)
    {
        using var cancellation = new CancellationTokenSource();
        var given = new TaskCompletionSource<CancellationToken>();
        var answer = new TaskCompletionSource<int>();
        var read = database.ReadAsync(
            token =>
            {
                given.SetResult(token);
                return answer.Task;
            },
            cancellation.Token);
        var givenToken = await given.Task.WaitAsync(StateWatch.HangLimit);
        await clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);

        if (cancelled)
        {
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => read);
        }
        else
        {
            clock.Advance(SeriesDatabase.AnswerLimit);
            await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => read);
        }

        Assert.IsTrue(givenToken.IsCancellationRequested);
        await clock.UntilNoTimerAsync();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LossSaysWhetherTheSaveHadStarted(bool whileSaving)
    {
        var lost = await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => database.ChangeAsync((_, _) =>
        {
            store.Available = !whileSaving;
            return whileSaving ? Task.FromResult(0) : throw new DatabaseLostException("planned");
        }));

        Assert.AreEqual(!whileSaving, lost.NothingSaved);
        Assert.AreEqual(0, store.OpenUnits);
        await clock.UntilNoTimerAsync();
    }

    [TestMethod]
    public async Task TimeoutOfTheProgramIsNotALoss() => await Assert.ThrowsExactlyAsync<TimeoutException>(
        () => database.ChangeAsync<int>((_, _) => throw new TimeoutException("planned")));
}
