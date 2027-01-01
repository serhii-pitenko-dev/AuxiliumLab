using System.Net;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests for recordings and figures and the JSON of their answers, without a database.</summary>
[TestClass]
public sealed class ResultsApiTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    private static readonly SeriesProgress Series = new()
    {
        Id = 12,
        State = SeriesState.Completed,
        Settings = new SeriesSettings { Episodes = 4 },
        Model = null,
        EnemyModel = null,
        ReadyMap = null,
        Recording = null,
        Recordings = 0,
        Seed = 5,
        Threads = 1,
        RequestedThreads = null,
        UsedThreads = null,
        Won = 2,
        Lost = 1,
        Failed = 1,
        Done = 4,
        Left = 0,
        RunningSeconds = 0,
        SecondsPerEpisode = null,
        EpisodesPerSecond = null,
        SecondsLeft = null,
        Created = Time,
        FirstStarted = Time,
        Ended = Time,
        FailureReason = null,
        LastErrorCode = "Unexpected",
        Queue = null,
    };

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("GET", "/api/series/abc/recordings", "id")]
    [DataRow("GET", "/api/series/1/recordings?skip=-1", "skip")]
    [DataRow("GET", "/api/series/1/recordings?skip=abc", "skip")]
    [DataRow("GET", "/api/series/1/recordings?take=0", "take")]
    [DataRow("GET", "/api/series/1/recordings?take=101", "take")]
    [DataRow("GET", "/api/series/1/recordings/abc", "number")]
    [DataRow("GET", "/api/series/1/recordings/2147483648", "number")]
    [DataRow("GET", "/api/series/abc/recordings/1", "id")]
    [DataRow("DELETE", "/api/series/abc/recordings", "id")]
    [DataRow("GET", "/api/series/abc/recordings/1/steps", "id")]
    [DataRow("GET", "/api/series/1/recordings/abc/steps", "number")]
    [DataRow("GET", "/api/series/1/recordings/1/steps?from=0", "from")]
    [DataRow("GET", "/api/series/1/recordings/1/steps?from=abc", "from")]
    [DataRow("GET", "/api/series/1/recordings/1/steps?take=0", "take")]
    [DataRow("GET", "/api/series/1/recordings/1/steps?take=101", "take")]
    [DataRow("GET", "/api/series/1/recordings/abc/state?step=0", "number")]
    [DataRow("GET", "/api/series/1/recordings/1/state", "step")]
    [DataRow("GET", "/api/series/1/recordings/1/state?step=-1", "step")]
    [DataRow("GET", "/api/series/1/recordings/1/state?step=abc", "step")]
    [DataRow("GET", "/api/series?origin=Other", "origin")]
    [DataRow("GET", "/api/series?origin=1", "origin")]
    [DataRow("GET", "/api/series/ids?origin=1", "origin")]
    [DataRow("GET", "/api/series?origin=Series,LiveRun&unfinished=true", "origin")]
    [DataRow("GET", "/api/series?unfinished=maybe", "unfinished")]
    [DataRow("GET", "/api/series?origin=LiveRun&unfinished=1", "unfinished")]
    [DataRow("GET", "/api/statistics/series?skip=-1", "skip")]
    [DataRow("GET", "/api/statistics/series?skip=abc", "skip")]
    [DataRow("GET", "/api/statistics/series?take=0", "take")]
    [DataRow("GET", "/api/statistics/series?take=101", "take")]
    [DataRow("GET", "/api/statistics", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=abc", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=1&seriesId=abc", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=1,2", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=9223372036854775808", "seriesId")]
    [DataRow("GET", "/api/statistics?seriesId=1&seriesId=2&seriesId=1", "seriesId")]
    public async Task RequestThatIsNotValidIsRejected(string method, string path, string field)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(new HttpMethod(method), path, null, [field], TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("GET", "/api/series/1/recordings")]
    [DataRow("GET", "/api/series/1/recordings/1")]
    [DataRow("GET", "/api/series/1/recordings/1/steps")]
    [DataRow("GET", "/api/series/1/recordings/1/state?step=0")]
    [DataRow("DELETE", "/api/series/1/recordings")]
    [DataRow("DELETE", "/api/series/1/recordings/1")]
    [DataRow("GET", "/api/series/1/recordings/ids")]
    [DataRow("GET", "/api/series/ids")]
    [DataRow("GET", "/api/trainings/ids")]
    [DataRow("GET", "/api/statistics/series/ids")]
    [DataRow("GET", "/api/series?origin=LiveRun&unfinished=true")]
    [DataRow("GET", "/api/statistics/series")]
    [DataRow("GET", "/api/statistics?seriesId=1")]
    public async Task WithoutADatabaseTheAnswerIsNotReady(string method, string path)
    {
        await using var host = new SeriesApi();

        await host.AssertFailedAsync(
            new HttpMethod(method),
            path,
            null,
            HttpStatusCode.ServiceUnavailable,
            "DatabaseNotReady",
            TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ThirtySeriesCanBeAskedForAndOneMoreCannot()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);
        var path = $"/api/statistics?{string.Join('&', Enumerable.Range(1, 30).Select(id => $"seriesId={id}"))}";

        Assert.EndsWith(""","readyMapGroups":[[13,12]]}""", await host.GetAsync(path, TestContext.CancellationToken));

        Assert.HasCount(30, saved.AskedSeries!);
        await host.AssertInvalidAsync(
            HttpMethod.Get, $"{path}&seriesId=31", null, ["seriesId"], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task SeriesHasItsSourceAndItsRecordingSettings()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        saved.Series = Series;
        var text = await host.GetAsync("/api/series/12", TestContext.CancellationToken);
        Assert.Contains("""
            "width":10,"height":10,"blockSharePercent":20,"mapSource":{"kind":"Generated","seriesId":null,"episode":null,"step":null},"recording":null,"recordings":0,
            """, text);

        // As the database gives the limits back.
        saved.Series = Series with
        {
            Settings = Series.Settings with { Map = null },
            ReadyMap = new ReadyMapSource { Width = 3, Height = 2, EnemyCount = 0, From = new RecordingStep(11, 345, 40) },
            Recording = new RecordingSettings { Outcome = EpisodeOutcome.ExitReached, PathFrom = 1.00m, PathTo = 1.50m },
            Recordings = 7,
        };
        text = await host.GetAsync("/api/series/12", TestContext.CancellationToken);
        Assert.Contains("""
            "width":3,"height":2,"blockSharePercent":null,"mapSource":{"kind":"Recording","seriesId":11,"episode":345,"step":40},"recording":{"outcome":"ExitReached","stepsFrom":null,"stepsTo":null,"pathFrom":1,"pathTo":1.5,"maximum":100,"withProbabilities":false},"recordings":7,
            """, text);

        saved.Series = saved.Series with { ReadyMap = new ReadyMapSource { Width = 3, Height = 2, EnemyCount = 4 } };
        text = await host.GetAsync("/api/series/12", TestContext.CancellationToken);
        Assert.Contains("""
            "mapSource":{"kind":"Json","seriesId":null,"episode":null,"step":null}
            """, text);
        Assert.Contains("""
            "enemies":{"way":null,"value":null,"count":4,"distance":null,"speed":2,"visionRadius":5,"brain":"Chaser","modelId":null,"modelName":null,"modelDeleted":false}
            """, text);
    }

    [TestMethod]
    public async Task RecordingHasTheFormOfTheSpec()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        var text = await host.GetAsync("/api/series/12/recordings/345", TestContext.CancellationToken);

        const string expected = """
            {"summary":{"episode":345,"outcome":"ExitReached","caughtBy":null,"turns":1,"steps":3,"allSteps":3,"blockedSteps":1,"shortestPath":2,"seed":-9,"saved":"2026-12-22T10:00:00+00:00"},
            "body":{"initialState":{"width":3,"height":2,"objects":[
            {"id":1,"kind":"actor","x":0,"y":0},
            {"id":2,"kind":"exit","x":2,"y":0},
            {"id":3,"kind":"block","x":1,"y":1}]},
            "steps":[
            {"number":1,"turn":1,"actor":1,"action":"right","result":"moved","changes":[{"id":1,"x":1,"y":0}],"probabilities":[1,2,3,60,4,5,6,7,12]},
            {"number":2,"turn":1,"actor":1,"action":"up","result":"blocked","changes":[],"probabilities":null},
            {"number":3,"turn":1,"actor":1,"action":"right","result":"moved","changes":[{"id":1,"x":2,"y":0}],"probabilities":null}]}}
            """;
        Assert.AreEqual(expected.ReplaceLineEndings(""), text);
        Assert.AreEqual((12L, 345), saved.AskedRecording);
    }

    [TestMethod]
    public async Task StepsAndMapsOfARecordingAreReadInPieces()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);
        const string path = "/api/series/12/recordings/345";

        const string first = """{"number":1,"turn":1,"actor":1,"actorPosition":{"x":0,"y":0},"action":"right","result":"moved","changes":[{"id":1,"from":{"x":0,"y":0},"to":{"x":1,"y":0}}],"visible":[{"y":0,"from":0,"to":2},{"y":1,"from":1,"to":1}],"newlySeen":[{"y":0,"from":2,"to":2},{"y":1,"from":1,"to":1}],"enemyView":null,"probabilities":[1,2,3,60,4,5,6,7,12]}""";
        const string second = """{"number":2,"turn":1,"actor":1,"actorPosition":{"x":1,"y":0},"action":"up","result":"blocked","changes":[],"visible":[{"y":0,"from":0,"to":2},{"y":1,"from":1,"to":1}],"newlySeen":[],"enemyView":null,"probabilities":null}""";
        const string third = """{"number":3,"turn":1,"actor":1,"actorPosition":{"x":1,"y":0},"action":"right","result":"moved","changes":[{"id":1,"from":{"x":1,"y":0},"to":{"x":2,"y":0}}],"visible":[{"y":0,"from":1,"to":2},{"y":1,"from":2,"to":2}],"newlySeen":[{"y":1,"from":2,"to":2}],"enemyView":null,"probabilities":null}""";
        foreach (var (query, items) in new[]
        {
            ("", $"{first},{second},{third}"),
            ("?from=1&take=100", $"{first},{second},{third}"),
            ("?from=2&take=1", second),
            ("?from=3", third),
            ("?from=4", ""),
            ("?from=2147483647&take=100", ""),
        })
        {
            Assert.AreEqual(
                $$"""{"items":[{{items}}],"total":3}""",
                await host.GetAsync($"{path}/steps{query}", TestContext.CancellationToken),
                query);
        }

        Assert.AreEqual(
            """{"width":3,"height":2,"objects":[{"id":1,"kind":"actor","x":1,"y":0},{"id":2,"kind":"exit","x":2,"y":0},{"id":3,"kind":"block","x":1,"y":1}],"visible":[{"y":0,"from":0,"to":2},{"y":1,"from":1,"to":1}],"explored":[{"y":0,"from":0,"to":2},{"y":1,"from":0,"to":1}],"enemyView":null,"actors":[{"id":1,"side":"Hero","number":null,"hasModel":true}]}""",
            await host.GetAsync($"{path}/state?step=2", TestContext.CancellationToken));
        await host.AssertFailedAsync(
            HttpMethod.Get,
            $"{path}/state?step=4",
            null,
            HttpStatusCode.NotFound,
            "RecordingStepNotFound",
            TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ListOfSeriesHasItsItemsAndTheirTotal()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        var text = await host.GetAsync("/api/series?skip=24&take=1", TestContext.CancellationToken);

        Assert.AreEqual((24, 1), saved.AskedSeriesPage);
        Assert.StartsWith("""{"items":[{"id":12,"state":"Completed",""", text);
        Assert.EndsWith("""],"total":25}""", text);
    }

    [TestMethod]
    [DataRow("", null, false)]
    [DataRow("?origin=LiveRun", SeriesOrigin.LiveRun, false)]
    [DataRow("?origin=series", SeriesOrigin.Series, false)]
    [DataRow("?unfinished=true", null, true)]
    [DataRow("?origin=&unfinished=", null, false)]
    [DataRow("?unfinished=false", null, false)]
    [DataRow("?origin=Series&unfinished=true&take=1", SeriesOrigin.Series, true)]
    public async Task FiltersOfTheListReachSimulation(string query, SeriesOrigin? origin, bool onlyUnfinished)
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        await host.GetAsync($"/api/series{query}", TestContext.CancellationToken);

        Assert.AreEqual(origin, saved.AskedFilter?.Origin);
        SeriesState[]? states =
            onlyUnfinished ? [SeriesState.Queued, SeriesState.Running, SeriesState.Interrupted] : null;
        CollectionAssert.AreEqual(states, saved.AskedFilter?.States?.Order().ToArray());
    }

    [TestMethod]
    public async Task ListOfRecordingsHasTheNumbersOfTheSeries()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        var text = await host.GetAsync("/api/series/12/recordings?skip=2&take=1", TestContext.CancellationToken);
        Assert.AreEqual((12L, 2, 1), saved.AskedPage);
        Assert.AreEqual(
            """
            {"items":[{"episode":345,"outcome":"ExitReached","caughtBy":null,"turns":1,"steps":3,"allSteps":3,"blockedSteps":1,"shortestPath":2,"seed":-9,"saved":"2026-12-22T10:00:00+00:00"}],"total":3,"maximum":5,"matching":8}
            """,
            text);

        saved.Recordings = new RecordingList([], 0, null, null);
        text = await host.GetAsync("/api/series/12/recordings", TestContext.CancellationToken);
        Assert.AreEqual((12L, 0, 20), saved.AskedPage);
        Assert.AreEqual("""{"items":[],"total":0,"maximum":null,"matching":null}""", text);
    }

    [TestMethod]
    public async Task UnreadableRecordingIsOneErrorInTheLog()
    {
        const string secret = "a detail for the log";
        var saved = new SavedData { Failure = new RecordingUnreadableException(secret) };
        await using var host = new SeriesApi(saved.Register);

        await host.AssertFailedAsync(
            HttpMethod.Get,
            "/api/series/12/recordings/345",
            null,
            HttpStatusCode.InternalServerError,
            "RecordingUnreadable",
            TestContext.CancellationToken);

        var error = host.Log.Events.Single(entry => entry.Exception == saved.Failure);
        Assert.AreEqual(LogEventLevel.Error, error.Level);
    }

    [TestMethod]
    public async Task MissingRecordingIsAWarningInTheLog()
    {
        var saved = new SavedData { Failure = new RecordingNotFoundException(12, 345) };
        await using var host = new SeriesApi(saved.Register);

        await host.AssertFailedAsync(
            HttpMethod.Get,
            "/api/series/12/recordings/345",
            null,
            HttpStatusCode.NotFound,
            "RecordingNotFound",
            TestContext.CancellationToken);

        var warning = host.Log.Events.Single(entry => entry.Exception == saved.Failure);
        Assert.AreEqual(LogEventLevel.Warning, warning.Level);
    }

    [TestMethod]
    public async Task StatisticsHaveEveryFigureOrNull()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        var text = await host.GetAsync("/api/statistics?seriesId=13&seriesId=12", TestContext.CancellationToken);

        Assert.AreSequenceEqual([13L, 12L], saved.AskedSeries!);
        Assert.StartsWith("""{"sameConditions":false,"series":[{"series":{"id":13,"state":"Completed","episodes":4,""", text);
        Assert.Contains(""" "won":2,"lost":1,"failed":1, """.Trim(), text);
        Assert.Contains("""
            "successRate":0.6666666666666666,"losses":[{"outcome":"TurnLimitReached","episodes":1}],"wonSteps":{"average":2.5,"median":2.5,"min":2,"max":3},"wonTurns":{"average":1,"median":1,"min":1,"max":1},"blockedSteps":{"count":1,"of":10,"value":0.1},"episodesWithCollisions":2,"walkedIntoEnemy":{"count":0,"of":0,"value":null},"enemiesInEachOthersWay":{"count":3,"of":4,"value":0.75},"pathRatio":1.25},{"series":{"id":12,
            """, text);
        Assert.EndsWith("""
            "successRate":null,"losses":[{"outcome":"TurnLimitReached","episodes":0}],"wonSteps":null,"wonTurns":null,"blockedSteps":{"count":0,"of":0,"value":null},"episodesWithCollisions":0,"walkedIntoEnemy":null,"enemiesInEachOthersWay":null,"pathRatio":null}],"readyMapGroups":[[13,12]]}
            """, text);
    }

    [TestMethod]
    public async Task PageOfFiguresHasTheSameItemsAsTheComparison()
    {
        var saved = new SavedData();
        await using var host = new SeriesApi(saved.Register);

        var page = await host.GetAsync("/api/statistics/series?skip=30&take=2", TestContext.CancellationToken);

        Assert.AreEqual((30, 2), saved.AskedFiguresPage);
        var comparison = await host.GetAsync("/api/statistics?seriesId=13&seriesId=12", TestContext.CancellationToken);
        const string start = """{"sameConditions":false,"series":""";
        const string end = ""","readyMapGroups":[[13,12]]}""";
        Assert.StartsWith(start, comparison);
        Assert.EndsWith(end, comparison);
        Assert.AreEqual($$"""{"items":{{comparison[start.Length..^end.Length]}},"total":35}""", page);

        await host.GetAsync("/api/statistics/series", TestContext.CancellationToken);
        Assert.AreEqual((0, 20), saved.AskedFiguresPage);
    }

    /// <summary>Answers of Simulation and Statistics.</summary>
    private sealed class SavedData
        : IGetSeries, IListSeries, IListRecordings, IGetRecording, ICompareSeries, IListSeriesFigures
    {
        private static readonly RecordingSummary Summary =
            new(345, EpisodeOutcome.ExitReached, CaughtBy: null, Turns: 1, Steps: 3, AllSteps: 3, BlockedSteps: 1, ShortestPath: 2, Seed: -9, Time);

        public SeriesProgress Series { get; set; } = ResultsApiTests.Series;

        public RecordingList Recordings { get; set; } = new([Summary], 3, 5, 8);

        /// <summary>Thrown for a recording when it is set.</summary>
        public Exception? Failure { get; init; }

        public (long Id, int Skip, int Take)? AskedPage { get; private set; }

        public (int Skip, int Take)? AskedSeriesPage { get; private set; }

        public SeriesFilter? AskedFilter { get; private set; }

        public (int Skip, int Take)? AskedFiguresPage { get; private set; }

        public (long Id, int Number)? AskedRecording { get; private set; }

        public IReadOnlyList<long>? AskedSeries { get; private set; }

        public void Register(IServiceCollection services) => services
            .AddSingleton<IGetSeries>(this)
            .AddSingleton<IListSeries>(this)
            .AddSingleton<IListRecordings>(this)
            .AddSingleton<IGetRecording>(this)
            .AddSingleton<ICompareSeries>(this)
            .AddSingleton<IListSeriesFigures>(this);

        public Task<SeriesProgress> ExecuteAsync(long id, CancellationToken cancellationToken) => Task.FromResult(Series);

        public Task<SeriesList> ExecuteAsync(
            SeriesFilter filter, int skip, int take, CancellationToken cancellationToken)
        {
            AskedFilter = filter;
            AskedSeriesPage = (skip, take);
            return Task.FromResult(new SeriesList([Series], 25));
        }

        public async Task<SeriesFiguresList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
        {
            AskedFiguresPage = (skip, take);
            return new SeriesFiguresList((await ExecuteAsync([13, 12], cancellationToken)).Series, 35);
        }

        public Task<RecordingList> ExecuteAsync(long seriesId, int skip, int take, CancellationToken cancellationToken)
        {
            AskedPage = (seriesId, skip, take);
            return Task.FromResult(Recordings);
        }

        public Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken)
        {
            AskedRecording = (seriesId, episode);
            var actor = new ActorId(1);
            return Failure is not null
                ? Task.FromException<Recording>(Failure)
                : Task.FromResult(new Recording(
                    Summary,
                    VisionRadius: 1,
                    EnemyVisionRadius: 5,
                    BrainKind.TrainedModel,
                    BrainKind.Random,
                    new WorldState(3, 2,
                    [
                        new GridObjectState(GridObjectKind.Actor, 1, new Position(0, 0)),
                        new GridObjectState(GridObjectKind.Exit, 2, new Position(2, 0)),
                        new GridObjectState(GridObjectKind.Block, 3, new Position(1, 1)),
                    ]),
                    [
                        new EpisodeStep(1, 1, actor, ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(1, 0))])
                        {
                            Probabilities = new MoveProbabilities(1, 2, 3, 60, 4, 5, 6, 7, 12),
                        },
                        new EpisodeStep(2, 1, actor, ActorAction.Up, StepResult.Blocked, []),
                        new EpisodeStep(3, 1, actor, ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(2, 0))]),
                    ]));
        }

        public Task<SeriesComparison> ExecuteAsync(IReadOnlyList<long> seriesIds, CancellationToken cancellationToken)
        {
            AskedSeries = seriesIds;
            var nothing = new SeriesFigures
            {
                Series = Series,
                SuccessRate = null,
                Losses = [new LossCount(EpisodeOutcome.TurnLimitReached, 0)],
                WonSteps = null,
                WonTurns = null,
                BlockedSteps = new CountedShare(0, 0),
                EpisodesWithCollisions = 0,
                WalkedIntoEnemy = null,
                EnemiesInEachOthersWay = null,
                PathRatio = null,
            };
            var everything = nothing with
            {
                Series = Series with { Id = 13 },
                SuccessRate = 2 / 3.0,
                Losses = [new LossCount(EpisodeOutcome.TurnLimitReached, 1)],
                WonSteps = new ValueSpread(2.5, 2.5, 2, 3),
                WonTurns = new ValueSpread(1, 1, 1, 1),
                BlockedSteps = new CountedShare(1, 10),
                EpisodesWithCollisions = 2,
                WalkedIntoEnemy = new CountedShare(0, 0),
                EnemiesInEachOthersWay = new CountedShare(3, 4),
                PathRatio = 1.25,
            };
            return Task.FromResult(new SeriesComparison(false, [everything, nothing], [[13, 12]]));
        }
    }
}
