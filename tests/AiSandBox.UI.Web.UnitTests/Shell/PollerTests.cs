using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Shell;

/// <summary>Requirement 3 of spec 0005.</summary>
[TestClass]
public sealed class PollerTests
{
    private readonly FakeTimeProvider clock = new(TestData.Now);
    private readonly List<TaskCompletionSource<int>> reads = [];
    private readonly List<int> shown = [];
    private readonly List<string> failures = [];

    [TestMethod]
    public async Task ReadsAgainFiveSecondsAfterTheEndOfTheLastRead()
    {
        using var poller = Create();
        var run = poller.RunAsync();
        Assert.HasCount(1, reads);

        // A slow read moves the next one.
        clock.Advance(TimeSpan.FromSeconds(8));
        Assert.HasCount(1, reads);
        reads[0].SetResult(1);
        clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.HasCount(1, reads);
        clock.Advance(TimeSpan.FromSeconds(0.1));

        Assert.HasCount(2, reads);
        AssertShown(1);
        poller.Dispose();
        reads[1].SetResult(2);
        await run;
    }

    [TestMethod]
    public async Task ReadNowEndsTheWait()
    {
        using var poller = Create();
        var run = poller.RunAsync();
        reads[0].SetResult(1);

        poller.ReadNow();

        WaitFor(() => reads.Count == 2);
        reads[1].SetResult(2);
        WaitFor(() => shown.Count == 2);
        AssertShown(1, 2);
        clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.HasCount(2, reads);
        poller.Dispose();
        await run;
    }

    [TestMethod]
    public async Task ReadNowDropsTheAnswerOfARunningReadAndWaitsForItsEnd()
    {
        using var poller = Create();
        var run = poller.RunAsync();

        poller.ReadNow();
        poller.ReadNow();

        Assert.HasCount(1, reads);
        reads[0].SetResult(1);
        Assert.HasCount(2, reads);
        Assert.IsEmpty(shown);
        reads[1].SetResult(2);
        AssertShown(2);
        poller.Dispose();
        await run;
    }

    [TestMethod]
    public async Task ReadNowWhileAnAnswerIsShownReadsAtOnce()
    {
        Poller poller = null!;
        using var created = poller = Create(answer =>
        {
            shown.Add(answer);
            if (answer == 1)
            {
                poller.ReadNow();
            }
        });
        var run = poller.RunAsync();

        reads[0].SetResult(1);

        Assert.HasCount(2, reads);
        poller.Dispose();
        reads[1].SetResult(2);
        await run;
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ClosedPollerReadsAndShowsNothing(bool isReading)
    {
        using var poller = Create();
        var run = poller.RunAsync();
        if (!isReading)
        {
            reads[0].SetResult(1);
        }

        poller.Dispose();
        poller.ReadNow();
        if (isReading)
        {
            reads[0].SetException(new ApiException(ErrorCodes.SeriesNotFound, 404));
        }

        await run;
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.HasCount(1, reads);
        Assert.HasCount(isReading ? 0 : 1, shown);
        Assert.IsEmpty(failures);
    }

    [TestMethod]
    public async Task FailureIsReportedOnceUntilASuccess()
    {
        using var poller = Create();
        var run = poller.RunAsync();

        FailNext(ErrorCodes.SeriesNotFound, 404);
        FailNext(ErrorCodes.SeriesNotFound, 404);
        Assert.AreEqual(ErrorCodes.SeriesNotFound, failures.Single());

        // The bar shows this one.
        FailNext(ErrorCodes.DatabaseNotReady, 503);
        FailNext(ErrorCodes.SeriesNotFound, 404);
        Assert.HasCount(1, failures);

        FailNext(ErrorCodes.Unexpected, 500);
        Assert.HasCount(2, failures);

        reads[^1].SetResult(1);
        clock.Advance(Poller.Interval);
        FailNext(ErrorCodes.Unexpected, 500);
        Assert.HasCount(3, failures);

        poller.Dispose();
        reads[^1].SetResult(1);
        await run;
    }

    [TestMethod]
    public async Task UntilSuccessRepeatsOnlyFailures()
    {
        using var poller = Create(untilSuccess: true);
        var run = poller.RunAsync();
        FailNext(ErrorCodes.DatabaseNotReady, 503);
        Assert.HasCount(2, reads);

        reads[1].SetResult(1);
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.HasCount(2, reads);

        poller.ReadNow();
        WaitFor(() => reads.Count == 3);
        poller.Dispose();
        reads[2].SetResult(2);
        await run;
    }

    /// <summary>The fake read ignores its token, so that a test sees when a read would overlap another one.</summary>
    [TestMethod]
    public async Task FinalAnswerEndsTheReadsUntilReadNow()
    {
        using var poller = Create(isFinal: () => shown[^1] == 2);
        var run = poller.RunAsync();
        reads[0].SetResult(1);
        clock.Advance(Poller.Interval);
        WaitFor(() => reads.Count == 2);
        reads[1].SetResult(2);
        WaitFor(() => shown.Count == 2);

        clock.Advance(TimeSpan.FromMinutes(5));
        Assert.HasCount(2, reads);
        poller.ReadNow();

        WaitFor(() => reads.Count == 3);
        poller.Dispose();
        reads[2].SetResult(3);
        await run;
    }

    private Poller Create(Action<int>? show = null, bool untilSuccess = false, Func<bool>? isFinal = null) => new(
        async _ =>
        {
            Assert.IsTrue(reads.TrueForAll(read => read.Task.IsCompleted), "Two reads at the same time.");
            reads.Add(new TaskCompletionSource<int>());
            var answer = await reads[^1].Task;
            return () => (show ?? shown.Add)(answer);
        },
        exception => failures.Add(exception.Code),
        untilSuccess,
        clock,
        isFinal);

    /// <summary>After the end of a wait by ReadNow the poller goes on in another thread.</summary>
    private static void WaitFor(Func<bool> condition) =>
        Assert.IsTrue(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(30)));

    private void AssertShown(params int[] expected) => CollectionAssert.AreEqual(expected, shown);

    private void FailNext(string code, int status)
    {
        reads[^1].SetException(new ApiException(code, status));
        clock.Advance(Poller.Interval);
    }
}
