using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>One recording in memory: read once, dropped after ten minutes, and never shown after its deletion.</summary>
[TestClass]
public sealed class RecordingKeeperTests : IDisposable
{
    private const long Series = 16;

    private readonly StateWatch watch = new();
    private readonly TestClock clock;
    private readonly Database database;
    private readonly RecordingKeeper keeper;

    public RecordingKeeperTests()
    {
        clock = new TestClock(watch);
        database = new Database(watch);
        keeper = new RecordingKeeper(database, clock);
    }

    public required TestContext TestContext { get; init; }

    public void Dispose() => keeper.Dispose();

    [TestMethod]
    public async Task ReadersAtTheSameTimeReadTheDatabaseOnce()
    {
        for (var round = 1; round <= 20; round++)
        {
            using var start = new Barrier(4);
            var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            {
                start.SignalAndWait();
                return GetAsync(episode: round);
            })).ToArray();
            await database.UntilLoadsAsync(round);
            database.Answer(round);

            var viewed = await Task.WhenAll(readers).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);

            Assert.ContainsSingle(viewed.Distinct());
            Assert.AreSame(viewed[0], await GetAsync(episode: round));
            Assert.AreEqual(round, database.Loads);
        }
    }

    [TestMethod]
    public async Task KeptForTenMinutesAfterTheLastRead()
    {
        var first = await LoadAsync();
        clock.Advance(TimeSpan.FromMinutes(9));
        Assert.AreSame(first, await GetAsync());

        // The first timer ends here and is followed by one for the rest.
        clock.Advance(TimeSpan.FromMinutes(1));
        await clock.UntilTimerAsync(TimeSpan.FromMinutes(9));
        clock.Advance(TimeSpan.FromMinutes(9) - TimeSpan.FromTicks(1));
        Assert.AreSame(first, await GetAsync());
        Assert.AreEqual(1, database.Loads);

        clock.Advance(TimeSpan.FromTicks(1));
        clock.Advance(RecordingKeeper.KeepTime);
        await clock.UntilNoTimerAsync();
        Assert.AreNotSame(first, await LoadAsync());
        Assert.AreEqual(2, database.Loads);
    }

    [TestMethod]
    public async Task FailedLoadIsNotKept()
    {
        var first = GetAsync();
        var second = GetAsync();
        await database.UntilLoadsAsync(1);
        database.Fail(1, new DatabaseNotReadyException());

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => first);
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => second);
        await clock.UntilNoTimerAsync();
        Assert.IsNotNull(await LoadAsync());
        Assert.AreEqual(2, database.Loads);
    }

    [TestMethod]
    public async Task ReaderThatGoesAwayDoesNotEndTheLoad()
    {
        using var gone = new CancellationTokenSource();
        var first = keeper.GetAsync(Series, 1, gone.Token);
        await database.UntilLoadsAsync(1);
        var second = GetAsync();

        await gone.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        Assert.IsFalse(database.WasCancelled(1));
        database.Answer(1);

        Assert.IsNotNull(await second);
        Assert.AreEqual(1, database.Loads);
    }

    [TestMethod]
    public async Task DroppedRecordingIsReadAgain()
    {
        var first = await LoadAsync();

        keeper.Drop(Series + 1);
        Assert.AreSame(first, await GetAsync());
        keeper.Drop(Series);
        await clock.UntilNoTimerAsync();

        Assert.AreNotSame(first, await LoadAsync());
    }

    /// <summary>The load has seen the recording before its deletion, but ends after it.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true, DisplayName = "Another recording has taken its place")]
    public async Task RecordingDeletedWhileItIsReadIsNotShown(bool replaced)
    {
        var readers = new[] { GetAsync(), GetAsync() };
        await database.UntilLoadsAsync(1);
        if (replaced)
        {
            _ = keeper.GetAsync(Series + 1, 1, CancellationToken.None);
            await database.UntilLoadsAsync(2);
        }

        keeper.Drop(Series);
        database.Deleted = new RecordingNotFoundException(Series, 1);
        database.Answer(1);

        foreach (var reader in readers)
        {
            await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => reader);
        }
    }

    /// <summary>The end of the load and the drop at the same moment. Whoever asks after the drop never gets the recording.</summary>
    [TestMethod]
    public async Task DropDuringTheEndOfALoadIsNeverLost()
    {
        for (var round = 1; round <= 200; round++)
        {
            database.Deleted = null;
            var load = database.Loads + 1;
            var readers = new[] { GetAsync(), GetAsync() };
            await database.UntilLoadsAsync(load);
            using var start = new Barrier(2);
            var deletion = Task.Run(() =>
            {
                database.Deleted = new RecordingNotFoundException(Series, 1);
                start.SignalAndWait();
                keeper.Drop(Series);
            });
            start.SignalAndWait();
            database.Answer(load);
            await deletion;

            await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => GetAsync());
            foreach (var reader in readers)
            {
                // One that ended before the drop has the recording, as before the deletion.
                await ((Task)reader).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                Assert.IsTrue(
                    reader.IsCompletedSuccessfully || reader.Exception?.InnerException is RecordingNotFoundException,
                    $"Round {round}: {reader.Exception}");
            }
        }
    }

    /// <summary>Two tabs with different recordings.</summary>
    [TestMethod]
    public async Task ReaderOfAReplacedRecordingGetsItWithoutAnotherLoad()
    {
        var first = GetAsync(episode: 1);
        await database.UntilLoadsAsync(1);
        var second = GetAsync(episode: 2);
        await database.UntilLoadsAsync(2);

        database.Answer(1);
        database.Answer(2);

        Assert.AreNotSame(await first, await second);
        Assert.AreSame(await second, await GetAsync(episode: 2));
        Assert.AreEqual(2, database.Loads);
        keeper.Dispose();
        await clock.UntilNoTimerAsync();
    }

    private Task<ViewedEpisode> GetAsync(int episode = 1) =>
        keeper.GetAsync(Series, episode, CancellationToken.None).WaitAsync(StateWatch.HangLimit);

    /// <summary>Reads and answers the load that this needs.</summary>
    private async Task<ViewedEpisode> LoadAsync()
    {
        var load = database.Loads + 1;
        var viewed = GetAsync();
        await database.UntilLoadsAsync(load);
        database.Answer(load);
        return await viewed;
    }

    /// <summary>Every load waits for the test. They are numbered from 1.</summary>
    private sealed class Database(StateWatch watch) : IGetRecording
    {
        private readonly Lock gate = new();
        private readonly List<(TaskCompletionSource<Recording> Answer, CancellationToken Token)> loads = [];

        /// <summary>When it is set, new loads fail with it at once.</summary>
        public Exception? Deleted { get; set; }

        public int Loads
        {
            get
            {
                lock (gate)
                {
                    return loads.Count;
                }
            }
        }

        public Task UntilLoadsAsync(int count) => watch.UntilAsync(() => Loads >= count, $"{count} loads");

        public bool WasCancelled(int load) => Get(load).Token.IsCancellationRequested;

        public void Answer(int load) => Get(load).Answer.SetResult(new Recording(
            new RecordingSummary(1, EpisodeOutcome.ExitReached, null, 1, 0, 0, 0, 2, 1, default),
            VisionRadius: 5,
            EnemyVisionRadius: 5,
            BrainKind.Random,
            BrainKind.Random,
            TextWorld.Parse("A.E"),
            []));

        public void Fail(int load, Exception exception) => Get(load).Answer.SetException(exception);

        public Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken)
        {
            var answer = new TaskCompletionSource<Recording>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gate)
            {
                loads.Add((answer, cancellationToken));
            }

            if (Deleted is { } deleted)
            {
                answer.SetException(deleted);
            }

            watch.Pulse();
            return answer.Task;
        }

        private (TaskCompletionSource<Recording> Answer, CancellationToken Token) Get(int load)
        {
            lock (gate)
            {
                return loads[load - 1];
            }
        }
    }
}
