using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Api;

/// <summary>Requirement 4 of spec 0005, reads. The continuations of the fake clock run inside of Advance.</summary>
[TestClass]
public sealed class ApiReaderTests
{
    private readonly FakeTimeProvider clock = new(TestData.Now);
    private readonly NotificationHistory history;
    private readonly ServerAvailability availability;
    private readonly ApiReader reader;

    private int tries;

    public ApiReaderTests()
    {
        history = new NotificationHistory(clock);
        availability = new ServerAvailability(history);
        reader = new ApiReader(availability, clock);
    }

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ReadThatSucceedsAtTheFourthTryDoesNotShowTheBar()
    {
        var read = reader.ReadAsync(FailTimes(3), TestContext.CancellationToken);

        Assert.AreEqual(1, tries);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(2, tries);
        clock.Advance(TimeSpan.FromSeconds(1.9));
        Assert.AreEqual(2, tries);
        clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.AreEqual(3, tries);
        clock.Advance(TimeSpan.FromSeconds(4));

        Assert.AreEqual(4, await read);
        Assert.IsTrue(availability.IsAvailable);
        Assert.IsEmpty(history.Entries);
    }

    [TestMethod]
    public async Task FourFailuresShowTheBarAndTheNextSuccessRemovesIt()
    {
        await FailAsync();

        Assert.AreEqual(4, tries);
        Assert.IsFalse(availability.IsAvailable);
        var begin = history.Entries.Single();
        Assert.AreEqual(NotificationLevel.Warning, begin.Level);
        Assert.AreEqual(ServerAvailability.UnavailableText, begin.Text);

        await reader.ReadAsync(_ => Task.FromResult(true), TestContext.CancellationToken);

        Assert.IsTrue(availability.IsAvailable);
        Assert.HasCount(2, history.Entries);
        Assert.AreEqual(ServerAvailability.AvailableText, history.Entries.First().Text);
    }

    [TestMethod]
    public async Task ReadWithoutTheDatabaseDoesNotRemoveTheBarOfTheDatabase()
    {
        await FailAsync();

        await ReadWithoutDatabaseAsync();
        Assert.IsFalse(availability.IsAvailable);
        await reader.ReadAsync(_ => Task.FromResult(true), TestContext.CancellationToken);

        Assert.IsTrue(availability.IsAvailable);
        Assert.HasCount(2, history.Entries);
    }

    [TestMethod]
    public async Task ReadWithoutTheDatabaseRemovesTheBarOfTheServer()
    {
        var read = reader.ReadAsync(
            FailTimes(int.MaxValue), ApiReader.DefaultLimit, TestContext.CancellationToken, needsDatabase: false);
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Advance(TimeSpan.FromSeconds(2));
        clock.Advance(TimeSpan.FromSeconds(4));
        await Assert.ThrowsExactlyAsync<ApiException>(() => read);
        Assert.IsFalse(availability.IsAvailable);

        await ReadWithoutDatabaseAsync();

        Assert.IsTrue(availability.IsAvailable);
    }

    /// <summary>The database is missed later than the server, or the other way round.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OnlyTheDatabaseRemovesTheBarWhenBothKindsOfReadsHaveFailed(bool databaseIsFirst)
    {
        foreach (var needsDatabase in new[] { databaseIsFirst, !databaseIsFirst })
        {
            var read = reader.ReadAsync(
                FailTimes(int.MaxValue), ApiReader.DefaultLimit, TestContext.CancellationToken, needsDatabase);
            foreach (var seconds in new[] { 1, 2, 4 })
            {
                clock.Advance(TimeSpan.FromSeconds(seconds));
            }

            await Assert.ThrowsExactlyAsync<ApiException>(() => read);
        }

        await ReadWithoutDatabaseAsync();
        Assert.IsFalse(availability.IsAvailable);
        Assert.HasCount(1, history.Entries);
        await reader.ReadAsync(_ => Task.FromResult(true), TestContext.CancellationToken);

        Assert.IsTrue(availability.IsAvailable);
        Assert.HasCount(2, history.Entries);
    }

    [TestMethod]
    public async Task ReadUntilAvailableGoesOnLikePolling()
    {
        var read = reader.ReadUntilAvailableAsync(FailTimes(6), TestContext.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Advance(TimeSpan.FromSeconds(2));
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.AreEqual(4, tries);
        Assert.IsFalse(availability.IsAvailable);

        clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.AreEqual(4, tries);
        clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.AreEqual(5, tries);
        clock.Advance(TimeSpan.FromSeconds(5));
        clock.Advance(TimeSpan.FromSeconds(5));

        Assert.AreEqual(7, await read);
        Assert.IsTrue(availability.IsAvailable);
    }

    [TestMethod]
    public async Task WhileTheBarIsOnAReadIsTriedOnce()
    {
        await FailAsync();
        tries = 0;

        await Assert.ThrowsExactlyAsync<ApiException>(
            () => reader.ReadAsync(FailTimes(int.MaxValue), TestContext.CancellationToken));

        Assert.AreEqual(1, tries);
        Assert.HasCount(1, history.Entries);
    }

    [TestMethod]
    [DataRow(10)]
    [DataRow(60)]
    public async Task ReadWithoutAnswerIsTriedAgainAfterItsLimit(int limitInSeconds)
    {
        var limit = TimeSpan.FromSeconds(limitInSeconds);
        var read = reader.ReadAsync(
            token => ++tries == 1 ? TestData.NeverAsync<int>(token) : Task.FromResult(tries),
            limit,
            TestContext.CancellationToken);

        clock.Advance(limit - TimeSpan.FromMilliseconds(1));
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(1, tries);
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.AreEqual(2, await read);
    }

    [TestMethod]
    public async Task RefusalIsNotTriedAgain()
    {
        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => reader.ReadAsync<int>(
            _ =>
            {
                tries++;
                throw new ApiException(ErrorCodes.SeriesNotFound, 404);
            },
            TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.SeriesNotFound, exception.Code);
        Assert.AreEqual(1, tries);
        Assert.IsTrue(availability.IsAvailable);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LeavingThePageEndsTheReadWithoutTheBar(bool isBetweenTries)
    {
        using var closing = new CancellationTokenSource();
        var read = reader.ReadAsync(
            isBetweenTries ? FailTimes(int.MaxValue) : TestData.NeverAsync<int>, closing.Token);

        await closing.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
        Assert.IsTrue(availability.IsAvailable);
        Assert.IsEmpty(history.Entries);
    }

    private Task<bool> ReadWithoutDatabaseAsync() => reader.ReadAsync(
        _ => Task.FromResult(true), ApiReader.DefaultLimit, TestContext.CancellationToken, needsDatabase: false);

    private async Task FailAsync()
    {
        var read = reader.ReadAsync(FailTimes(int.MaxValue), TestContext.CancellationToken);
        foreach (var seconds in new[] { 1, 2, 4 })
        {
            clock.Advance(TimeSpan.FromSeconds(seconds));
        }

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => read);
        Assert.AreEqual(ErrorCodes.DatabaseNotReady, exception.Code);
    }

    /// <summary>Answers with the number of the try after the given number of failures.</summary>
    private Func<CancellationToken, Task<int>> FailTimes(int failures) =>
        _ => ++tries > failures ? Task.FromResult(tries) : Task.FromException<int>(TestData.NotReady());
}
