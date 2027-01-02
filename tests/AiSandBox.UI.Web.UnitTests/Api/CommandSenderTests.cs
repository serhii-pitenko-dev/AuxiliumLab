using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Api;

/// <summary>Requirement 4 of spec 0005, commands.</summary>
[TestClass]
public sealed class CommandSenderTests
{
    private readonly FakeTimeProvider clock = new(TestData.Now);
    private readonly FakeApi api = new();
    private readonly CommandSender commands;

    public CommandSenderTests() => commands = new CommandSender(api, clock);

    [TestMethod]
    [DataRow(ErrorCodes.DatabaseNotReady, 503, false)]
    [DataRow(ErrorCodes.DatabaseLost, 503, true)]
    [DataRow(ErrorCodes.SeriesStateConflict, 409, false)]
    public async Task FailedCommandIsSentOnce(string code, int status, bool isUnconfirmed)
    {
        api.SeriesCommand = _ => throw new ApiException(code, status);

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => commands.SendAsync(token => api.StopSeriesAsync(16, token)));
        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.AreEqual(code, exception.Code);
        Assert.AreEqual(isUnconfirmed, exception.IsUnconfirmed);
        Assert.HasCount(1, api.Calls);
    }

    [TestMethod]
    public async Task CommandWithoutAnswerIsUnconfirmedAfterAMinuteAndSentOnce()
    {
        api.SeriesCommand = TestData.NeverAsync<bool>;

        var command = commands.SendAsync(token => api.StopSeriesAsync(16, token));
        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.IsFalse(command.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => command);
        Assert.IsTrue(exception.IsUnconfirmed);
        Assert.HasCount(1, api.Calls);
    }

    [TestMethod]
    public async Task StartIsRepeatedWithTheSameKeyAndContent()
    {
        var start = new SeriesStart(new StartSeriesDto { Episodes = 5 });
        List<StartSeriesDto> sent = [];
        api.StartSeries = (series, _, _) =>
        {
            sent.Add(series);
            return sent.Count < 4 ? throw TestData.Lost() : Task.FromResult(new SeriesStartedDto(7, 1));
        };

        var started = await SendAsync(start);

        Assert.AreEqual(7, started.Id);
        Assert.IsNull(start.Unconfirmed);
        CollectionAssert.AreEqual(Enumerable.Repeat($"start {start.RequestKey}", 4).ToArray(), api.Calls.ToArray());
        Assert.IsTrue(sent.TrueForAll(series => ReferenceEquals(series, start.Series)));
    }

    [TestMethod]
    public async Task StartOfATrainingIsRepeatedWithTheSameKey()
    {
        var start = new TrainingStart(new StartTrainingDto());
        api.StartTraining = (_, _, _) =>
            api.Calls.Count < 2 ? throw TestData.Lost() : Task.FromResult(new TrainingStartedDto(3, "Mine", 1));

        var sending = commands.StartTrainingAsync(start);
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.AreEqual(3, (await sending).Id);
        Assert.AreSequenceEqual(Enumerable.Repeat($"start training {start.RequestKey}", 2), api.Calls);
    }

    /// <summary>AC-12 of spec 0022: a lost answer, then 503, then the same start again.</summary>
    [TestMethod]
    public async Task StartOfAnExperimentKeepsItsKeyUntilItIsConfirmed()
    {
        var start = new ExperimentStart(new StartExperimentDto { Variants = 2 });
        List<StartExperimentDto> sent = [];
        api.StartExperiment = (experiment, _, _) =>
        {
            sent.Add(experiment);
            throw (sent.Count == 1 ? TestData.Lost() : TestData.NotReady());
        };

        var sending = commands.StartExperimentAsync(start);
        foreach (var seconds in new[] { 1, 2, 4 })
        {
            clock.Advance(TimeSpan.FromSeconds(seconds));
        }

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => sending);
        Assert.IsTrue(exception.IsUnconfirmed);

        api.StartExperiment = (experiment, _, _) =>
        {
            sent.Add(experiment);
            return Task.FromResult(new ExperimentStartedDto(7, "Exits", 1));
        };
        Assert.AreEqual(7, (await commands.StartExperimentAsync(start)).Id);
        Assert.IsNull(start.Unconfirmed);
        Assert.AreSequenceEqual(Enumerable.Repeat($"start experiment {start.RequestKey}", 5), api.Calls);
        Assert.IsTrue(sent.TrueForAll(experiment => ReferenceEquals(experiment, start.Experiment)));
    }

    [TestMethod]
    public async Task StartWithoutTheTrainerIsRefusedAtOnce()
    {
        api.StartTraining = (_, _, _) => throw new ApiException(ErrorCodes.TrainerNotAvailable, 503);

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => commands.StartTrainingAsync(new TrainingStart(new StartTrainingDto())));

        Assert.IsFalse(exception.IsUnconfirmed);
        Assert.HasCount(1, api.Calls);
    }

    [TestMethod]
    public async Task StartWithoutAnswerIsSentFourTimes()
    {
        api.StartSeries = (_, _, token) => TestData.NeverAsync<SeriesStartedDto>(token);

        var sending = commands.StartSeriesAsync(new SeriesStart(new StartSeriesDto()));
        foreach (var seconds in new[] { 60, 1, 60, 2, 60, 4, 60 })
        {
            Assert.IsFalse(sending.IsCompleted);
            clock.Advance(TimeSpan.FromSeconds(seconds));
        }

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => sending);
        Assert.IsTrue(exception.IsUnconfirmed);
        Assert.HasCount(4, api.Calls);
    }

    [TestMethod]
    [DataRow(ErrorCodes.DatabaseNotReady, 503, 4)]
    [DataRow(ErrorCodes.ValidationFailed, 400, 2)]
    public async Task UnknownOutcomeStaysUnknownWhateverALaterTryAnswers(string code, int status, int expectedTries)
    {
        var start = new SeriesStart(new StartSeriesDto());
        api.StartSeries = (_, _, _) =>
            throw (api.Calls.Count == 1 ? TestData.Lost() : new ApiException(code, status));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => SendAsync(start));

        Assert.AreEqual(ErrorCodes.DatabaseLost, exception.Code);
        Assert.HasCount(expectedTries, api.Calls);

        // The same start sent again by the user, now only refused.
        api.StartSeries = (_, _, _) => throw new ApiException(code, status);
        exception = await Assert.ThrowsExactlyAsync<ApiException>(() => SendAsync(start));

        Assert.IsTrue(exception.IsUnconfirmed);
    }

    [TestMethod]
    public async Task StartThatNeverReachedTheDatabaseIsRefused()
    {
        var start = new SeriesStart(new StartSeriesDto());
        api.StartSeries = (_, _, _) => throw TestData.NotReady();

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(() => SendAsync(start));

        Assert.AreEqual(ErrorCodes.DatabaseNotReady, exception.Code);
        Assert.IsNull(start.Unconfirmed);
        Assert.HasCount(4, api.Calls);
    }

    [TestMethod]
    public async Task RefusedStartIsNotRepeated()
    {
        api.StartSeries = (_, _, _) => throw new ApiException(ErrorCodes.ValidationFailed, 400);

        await Assert.ThrowsExactlyAsync<ApiException>(() => SendAsync(new SeriesStart(new StartSeriesDto())));

        Assert.HasCount(1, api.Calls);
    }

    [TestMethod]
    public void KeyOfEveryStartIsNewAndAllowedInTheHeader()
    {
        var first = new SeriesStart(new StartSeriesDto()).RequestKey;
        var second = new SeriesStart(new StartSeriesDto()).RequestKey;

        Assert.AreNotEqual(first, second);
        Assert.IsTrue(first.Length <= 100 && first.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'));
    }

    private Task<SeriesStartedDto> SendAsync(SeriesStart start)
    {
        var sending = commands.StartSeriesAsync(start);
        foreach (var seconds in new[] { 1, 2, 4 })
        {
            clock.Advance(TimeSpan.FromSeconds(seconds));
        }

        return sending;
    }
}
