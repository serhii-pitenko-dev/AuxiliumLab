using System.Net;
using System.Text.Json;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests of trainings and models and the JSON of their answers, without a database and without a trainer.</summary>
[TestClass]
public sealed class TrainingsApiTests
{
    private const string Path = "/api/trainings";
    private static readonly DateTimeOffset Time = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    private static readonly TrainingProgress Failed = new()
    {
        Id = 7,
        Name = "Mine",
        Experiment = null,
        State = TrainingState.Failed,
        // As the database gives them back.
        Settings = new TrainingSettings { ExitReward = 2.50m, Penalty = -1.00m, WallPenalty = 0.0000m, ThresholdPercent = 80 },
        Seed = -5,
        Stages =
        [
            new TrainingStageProgress
            {
                Number = 1,
                Settings = new TrainingStageSettings(10, 20, 100, 200),
                Games = 8,
                StepsPerGame = 2048,
                State = TrainingStageState.Running,
                Episodes = 120,
                FoundExitRate = 0.25,
                CaughtRate = 0,
                TurnLimitRate = 0.75,
                BlockedSteps = new CountedShare(1, 4),
                WalkedIntoEnemy = new CountedShare(0, 0),
                EnemiesInEachOthersWay = null,
                GamesWithFewerEnemies = null,
                AverageWonSteps = 12.5,
                RunningSeconds = 61,
                SecondsPerEpisode = 0.5125,
            },
        ],
        Trainer = new TrainerStarted(
            new Dictionary<string, string> { ["batch_size"] = "256" }, new Dictionary<string, string> { ["torch"] = "2.16.0" }),
        Created = Time,
        Started = Time,
        Ended = Time,
        RunningSeconds = 61,
        SecondsPerEpisode = 0.75,
        TimeLeft = new TimeLeft(TimeLeftState.Finishing, null, 90.5, 34, 3, 0.25),
        Points = 7,
        ThresholdNotReached = false,
        Failure = new TrainingFailure(
            TrainingFailureReason.TrainerFailed, Time, Stage: 1, Episodes: 120, "0123456789abcdef0123456789abcdef", "<b>text</b>"),
        Sides = [new LearningSideProgress(ActorSide.Hero, 3, HasUsableModel: false)],
        OpponentModel = null,
        Queue = null,
    };

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task TrainingHasEverythingThatIsShown()
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        Assert.AreEqual(
            """
            {"id":7,"name":"Mine","experiment":null,"state":"Failed","learns":"Hero","learningsPerPhase":null,
            "sides":[{"side":"Hero","learnings":3,"hasUsableModel":false,"seesEnemies":false}],
            "blockSharePercent":20,"actorSpeed":3,"visionRadius":5,"brain":null,"modelId":null,"modelName":null,"modelDeleted":false,
            "enemies":{"way":"FixedNumber","value":null,"count":0,"distance":5,"speed":2,"visionRadius":5,"brain":null,"modelId":null,"modelName":null,"modelDeleted":false},
            "exitReward":2.5,"caughtPenalty":null,"penalty":-1,"wallPenalty":0,"enemyRewards":null,"thresholdPercent":80,"seed":-5,
            "stages":[{"number":1,"width":10,"height":20,"episodesToPlay":100,"maxTurns":200,"withEnemies":false,"enemyCount":0,"isEnemyCountTyped":false,"thresholdPercent":80,
            "games":8,"stepsPerGame":2048,"state":"Running",
            "episodes":120,"foundExitRate":0.25,"caughtRate":0,"turnLimitRate":0.75,
            "blockedSteps":{"count":1,"of":4,"value":0.25},"walkedIntoEnemy":{"count":0,"of":0,"value":null},"enemiesInEachOthersWay":null,
            "gamesWithFewerEnemies":null,"averageWonSteps":12.5,"runningSeconds":61,"secondsPerEpisode":0.5125}],
            "learningParameters":{"batch_size":"256"},"versions":{"torch":"2.16.0"},
            "created":"2026-12-22T10:00:00+00:00","started":"2026-12-22T10:00:00+00:00","ended":"2026-12-22T10:00:00+00:00",
            "runningSeconds":61,"secondsPerEpisode":0.75,"timeLeft":{"state":"Finishing","stageSeconds":null,"trainingSeconds":90.5,"episodes":34,"learnings":3,"secondsPerEpisode":0.25},"points":7,"thresholdNotReached":false,
            "failure":{"code":"TrainerFailed","time":"2026-12-22T10:00:00+00:00","stage":1,"episodes":120,
            "traceId":"0123456789abcdef0123456789abcdef","trainerText":"<b>text</b>"},
            "hasUsableModel":false,"queue":null}
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}/7", TestContext.CancellationToken));
        Assert.AreEqual(
            """
            {"items":[{"id":8,"name":"Next","experiment":{"id":3,"name":"Exits","variant":2},"state":"Queued","sides":["Hero"],"currentStage":null,"created":"2026-12-22T10:00:00+00:00",
            "runningSeconds":0,"points":4,"queue":{"before":2,"heldBy":{"kind":"Series","id":3,"name":null,"state":"Interrupted"}}}],"total":9}
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}?skip=1&take=2", TestContext.CancellationToken));
        Assert.AreEqual((1, 2), trainings.Page);
        Assert.AreEqual(
            """[{"id":7,"name":"Mine","side":"Hero","visionRadius":5,"seesEnemies":false,"trainingFailed":true}]""",
            await host.GetAsync("/api/models", TestContext.CancellationToken));
    }

    /// <summary>A missing value, 0 and a value below 0 stay what they are.</summary>
    [TestMethod]
    public async Task PointsHaveCountsAndOnlyTheSidesThatLearn()
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        Assert.AreEqual(
            """
            [{"number":3,"stage":2,"runningMilliseconds":61234,"totalEpisodes":5000000000,"totalSteps":70000000000,
            "episodes":10,"exits":3,"catches":5,"turnLimits":2,"steps":140,
            "collisions":{"blockedSteps":5000000000,"walkedIntoEnemy":1,"enemySteps":6000000000,"enemyStepsBlockedByEnemy":7},
            "sides":[{"side":"Hero","rewardSum":-1.5,"rewardEpisodes":10,"randomness":0.625,"prediction":null},
            {"side":"Enemy","rewardSum":0,"rewardEpisodes":0,"randomness":0,"prediction":-3}]}]
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}/7/points?after=2", TestContext.CancellationToken));
        Assert.AreEqual((7L, 2), trainings.AskedPoints);
        await host.GetAsync($"{Path}/7/points", TestContext.CancellationToken);
        Assert.AreEqual((7L, 0), trainings.AskedPoints);

        foreach (var after in new[] { "-1", "x", "2147483648" })
        {
            await host.AssertInvalidAsync(
                HttpMethod.Get, $"{Path}/7/points?after={after}", null, ["after"], TestContext.CancellationToken);
        }

        trainings.Failure = new TrainingNotFoundException(7);
        await host.AssertFailedAsync(
            HttpMethod.Get, $"{Path}/7/points", null, HttpStatusCode.NotFound, "TrainingNotFound", TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("{}")]
    public async Task OmittedSettingsGetTheirDefaults(string body)
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual($"{Path}/7", response.Headers.Location?.AbsolutePath);
        var command = trainings.Started!;
        Assert.AreEqual(new StartTrainingCommand(new TrainingSettings(), command.Seed), command);
        Assert.AreEqual(
            $$"""{"id":7,"name":"Mine","seed":{{command.Seed}}}""",
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task StartPassesEverySettingOnAndARepeatedOneIs200()
    {
        var trainings = new FakeTrainings { Creates = false };
        await using var host = new SeriesApi(trainings.Register);
        const string body = """
            {"name":"x","blockSharePercent":50,"actorSpeed":10,"visionRadius":10,"exitReward":100,"penalty":-99.990,"wallPenalty":-0.00050,
             "thresholdPercent":100,"seed":3,"stages":[{"width":10,"height":20,"episodes":100,"maxTurns":2000,"withEnemies":false},{"width":20,"height":10},{"width":150,"height":10}]}
            """;

        using var response = await host.SendAsync(
            HttpMethod.Post, Path, Json(body), TestContext.CancellationToken, ("Idempotency-Key", "key"));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var command = trainings.Started!;
        Assert.AreEqual(
            new TrainingSettings
            {
                BlockSharePercent = 50,
                ActorSpeed = 10,
                VisionRadius = 10,
                ExitReward = 100,
                Penalty = -99.99m,
                WallPenalty = -0.0005m,
                ThresholdPercent = 100,
            },
            command.Settings);
        Assert.AreSequenceEqual([new(10, 20, 100, 2000), new(20, 10, 10_000, 400), new(150, 10, 10_000, 2000)], command.Stages!);
        Assert.AreEqual(("x", 3L, "key"), (command.Name, command.Seed, command.RequestKey));
    }

    [TestMethod]
    [DataRow("""{"actorSpeed":11}""", "actorSpeed")]
    [DataRow("""{"exitReward":0.09}""", "exitReward")]
    [DataRow("""{"blockSharePercent":51,"actorSpeed":0,"visionRadius":0,"exitReward":0,"penalty":0.01,"thresholdPercent":0}""",
        "actorSpeed", "blockSharePercent", "exitReward", "penalty", "thresholdPercent", "visionRadius")]
    [DataRow("""{"blockSharePercent":-1,"visionRadius":11,"exitReward":100.01,"penalty":-100.01,"thresholdPercent":101}""",
        "blockSharePercent", "exitReward", "penalty", "thresholdPercent", "visionRadius")]
    [DataRow("""{"exitReward":1.234,"penalty":-1.001}""", "exitReward", "penalty")]
    [DataRow("""{"wallPenalty":0.1}""", "wallPenalty")]
    [DataRow("""{"wallPenalty":-1.0001}""", "wallPenalty")]
    [DataRow("""{"wallPenalty":-0.00001}""", "wallPenalty")]
    [DataRow("""{"name":""}""", "name")]
    [DataRow("""{"name":"x "}""", "name")]
    [DataRow("""{"name":"123456789012345678901234567890123456789012345678901"}""", "name")]
    [DataRow("""{"stages":[]}""", "stages")]
    [DataRow("""{"stages":[{},{},{},{},{},{},{},{},{},{},{}]}""", "stages")]
    [DataRow("""{"stages":[null]}""", "stages[0]")]
    [DataRow("""{"stages":[{}]}""", "stages[0].height", "stages[0].width")]
    [DataRow("""{"stages":[{"width":1,"height":10},{"width":151,"height":101},{"width":10,"height":0}]}""",
        "stages[0].width", "stages[1].height", "stages[1].width", "stages[2].height")]
    [DataRow("""{"actorSpeed":0,"stages":[{"width":150,"height":10}]}""", "actorSpeed")]
    [DataRow("""{"enemies":{"count":1},"stages":[{"width":30,"height":30,"enemyCount":0},{"width":30,"height":30,"enemyCount":51,"maxTurns":1000}]}""",
        "stages[0].enemyCount", "stages[1].enemyCount")]
    [DataRow("""{"enemies":{"count":1},"stages":[{"width":30,"height":30},{"width":30,"height":30,"enemyCount":1.5}]}""", "stages[1].enemyCount")]
    [DataRow("""{"enemies":{"count":1},"stages":[{"width":30,"height":30},{"width":30,"height":30,"withEnemies":false,"enemyCount":1}]}""",
        "stages[1].enemyCount")]
    [DataRow("""{"stages":[{"width":30,"height":30,"enemyCount":1}]}""", "stages[0].enemyCount")]
    [DataRow("""{"enemies":{"count":5},"stages":[{"width":150,"height":100,"enemyCount":50,"maxTurns":3000}]}""", "stages[0].maxTurns")]
    [DataRow("""{"enemies":{"count":1,"distance":5},"stages":[{"width":5,"height":5,"maxTurns":1000}]}""", "enemies.distance")]
    [DataRow("""{"actorSpeed":0,"stages":[{"width":0,"maxTurns":10000}]}""", "actorSpeed", "stages[0].height", "stages[0].width")]
    [DataRow("""{"actorSpeed":10,"stages":[{"width":10,"height":10},null,{"width":10,"height":10,"maxTurns":2001}]}""",
        "stages[1]", "stages[2].maxTurns")]
    [DataRow("""{"stages":[{"width":10,"height":10,"episodes":99,"maxTurns":0}]}""", "stages[0].episodes", "stages[0].maxTurns")]
    [DataRow("""{"stages":[{"width":10,"height":10,"episodes":1000001,"maxTurns":10001}]}""",
        "stages[0].episodes", "stages[0].maxTurns")]
    [DataRow("""{"actorSpeed":10,"stages":[{"width":10,"height":10,"maxTurns":2001}]}""", "stages[0].maxTurns")]
    [DataRow("""{"stages":[{"width":10,"height":10,"maxTurns":"x"}]}""", "stages[0].maxTurns")]
    [DataRow("""{"seed":9223372036854775808}""", "seed")]
    [DataRow("nonsense", "")]
    public async Task StartRejectsABodyThatIsNotValid(string body, params string[] fields)
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        await host.AssertInvalidAsync(HttpMethod.Post, Path, Json(body), fields, TestContext.CancellationToken);

        Assert.IsNull(trainings.Started);
    }

    [TestMethod]
    [DataRow("""
        {"blockSharePercent":0,"actorSpeed":1,"visionRadius":1,"exitReward":0.1,"penalty":-100,"thresholdPercent":1,
         "name":"x","seed":-9223372036854775808,"stages":[{"width":10,"height":10,"episodes":100,"maxTurns":1}]}
        """)]
    [DataRow("""
        {"blockSharePercent":50,"actorSpeed":2,"visionRadius":10,"exitReward":100,"penalty":0,"thresholdPercent":100,
         "name":"12345678901234567890123456789012345678901234567890","seed":9223372036854775807,
         "stages":[{"width":10,"height":10,"episodes":1000000,"maxTurns":10000}]}
        """)]
    public async Task EveryLimitIsAccepted(string body)
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);

        Assert.AreEqual(
            HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.IsNotNull(trainings.Started);
    }

    /// <summary>Spec 0023: 100,000 steps with 3 + 50 x 2 in a turn are 970 turns. The rule alone would give 75 enemies.</summary>
    [TestMethod]
    public async Task NumberOfAStageArrivesInTheCommandAndCountsForItsTurns()
    {
        var started = await StartAsync(
            """
            {"enemies":{"way":"PercentOfCells","value":0.5},"stages":[{"width":150,"height":100,"enemyCount":50},
             {"width":30,"height":30,"enemyCount":null},{"width":2,"height":1,"withEnemies":false}]}
            """);

        Assert.AreSequenceEqual(
            [
                new(150, 100, 10_000, 970, WithEnemies: true, EnemyCount: 50),
                new(30, 30, 10_000, 600, WithEnemies: true),
                new(2, 1, 10_000, 40),
            ],
            started.Stages!);
    }

    [TestMethod]
    public async Task AnswerHasTheNumberThatCountsAndWhetherItWasTyped()
    {
        var marked = new TrainingStageSettings(20, 20, 100, 50, WithEnemies: true);
        using var training = await GetAsync(Failed with
        {
            Settings = TrainingDefaults.Get(LearningMode.Hero, new EnemyAmount(EnemyWay.PercentOfCells, 3)),
            Stages =
            [
                Failed.Stages[0] with { Settings = marked with { EnemyCount = 4 }, GamesWithFewerEnemies = 12 },
                Failed.Stages[0] with { Settings = marked, GamesWithFewerEnemies = 0 },
                Failed.Stages[0] with { Settings = marked with { WithEnemies = false } },
            ],
        });

        Assert.AreSequenceEqual(
            [("4", "true", "12"), ("12", "false", "0"), ("0", "false", "null")],
            training.RootElement.GetProperty("stages").EnumerateArray().Select(stage => (
                stage.GetProperty("enemyCount").GetRawText(),
                stage.GetProperty("isEnemyCountTyped").GetRawText(),
                stage.GetProperty("gamesWithFewerEnemies").GetRawText())));
    }

    /// <summary>
    /// The room for the enemies is checked by Simulation, before the trainer and without the database: here both are off. One wrong
    /// value is one error, with the path of its field.
    /// </summary>
    [TestMethod]
    [DataRow("""{"enemies":{"count":45},"stages":[{"width":30,"height":30},{"width":10,"height":10,"maxTurns":1100}]}""", "enemies.count", "stage 2")]
    [DataRow("""{"enemies":{"way":"PercentOfCells","value":8.5,"distance":9},"stages":[{"width":10,"height":10}]}""", "enemies.value", "8.49")]
    [DataRow("""{"enemies":{"count":1},"stages":[{"width":10,"height":10,"enemyCount":45}]}""", "stages[0].enemyCount", "44")]
    public async Task EnemiesWithoutRoomAreRefusedWithoutTrainerAndDatabase(string body, string field, string text)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);

        var answer = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, answer);
        var error = JsonElement.Parse(answer).GetProperty("errors").EnumerateObject().Single();
        Assert.AreEqual(field, error.Name);
        Assert.Contains(text, error.Value[0].GetString()!);
    }

    [TestMethod]
    public async Task StagesAreProposedWithoutADatabase()
    {
        await using var host = new SeriesApi();

        Assert.AreEqual(
            """
            [{"width":38,"height":25,"episodes":10000,"maxTurns":760,"withEnemies":false,"enemyCount":0},{"width":75,"height":50,"episodes":10000,"maxTurns":1500,"withEnemies":false,"enemyCount":0},
            {"width":113,"height":75,"episodes":10000,"maxTurns":2000,"withEnemies":false,"enemyCount":0},{"width":150,"height":100,"episodes":10000,"maxTurns":2000,"withEnemies":false,"enemyCount":0}]
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}/proposed-stages?width=150&height=100&actorSpeed=10", TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("", "actorSpeed", "height", "width")]
    [DataRow("?width=9&height=101&actorSpeed=0", "actorSpeed", "height", "width")]
    [DataRow("?width=151&height=9&actorSpeed=11", "actorSpeed", "height", "width")]
    [DataRow("?width=x&height=10&actorSpeed=1", "width")]
    [DataRow("?width=30&height=30&actorSpeed=1&learns=Joint&enemyCount=51&enemySpeed=11&enemyDistance=101",
        "enemyCount", "enemyDistance", "enemySpeed", "learns")]
    [DataRow("?width=30&height=30&actorSpeed=1&learns=Enemies", "enemyCount")]
    [DataRow("?width=30&height=30&actorSpeed=1&enemyCount=1&enemyDistance=30", "enemyDistance")]
    public async Task WrongSizeOrSpeedGetsNoProposal(string query, params string[] fields)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            HttpMethod.Get, $"{Path}/proposed-stages{query}", null, fields, TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("", "name")]
    [DataRow("{}", "name")]
    [DataRow("""{"name":" "}""", "name")]
    public async Task RenameRejectsANameThatIsNotValid(string body, params string[] fields)
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        await host.AssertInvalidAsync(HttpMethod.Put, $"{Path}/7/name", Json(body), fields, TestContext.CancellationToken);

        Assert.IsNull(trainings.Renamed);
    }

    [TestMethod]
    public async Task RenameAndDeleteHaveNoAnswer()
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        using var renamed = await host.SendAsync(
            HttpMethod.Put, $"{Path}/7/name", Json("""{"name":"x"}"""), TestContext.CancellationToken);
        using var deleted = await host.SendAsync(HttpMethod.Delete, $"{Path}/7", null, TestContext.CancellationToken);

        Assert.AreEqual((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (renamed.StatusCode, deleted.StatusCode));
        Assert.AreEqual(((7L, "x"), 7L), (trainings.Renamed, trainings.Cancelled));
        await host.AssertInvalidAsync(HttpMethod.Delete, $"{Path}/x", null, ["id"], TestContext.CancellationToken);
        await host.AssertInvalidAsync(HttpMethod.Get, $"{Path}?take=101", null, ["take"], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task RefusalsHaveTheirCodes()
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);

        foreach (var (failure, status) in new (AppException, HttpStatusCode)[]
        {
            (new TrainerNotAvailableException("secret"), HttpStatusCode.ServiceUnavailable),
            (new TrainingNotFoundException(7), HttpStatusCode.NotFound),
            (new TrainingNameTakenException(), HttpStatusCode.Conflict),
            (new ModelDeletedException(7), HttpStatusCode.Conflict),
            (new TrainerFailedException("secret", "secret of the trainer"), HttpStatusCode.InternalServerError),
            (new ModelUnreadableException("secret"), HttpStatusCode.InternalServerError),
        })
        {
            trainings.Failure = failure;
            using var response = await host.SendAsync(HttpMethod.Post, Path, null, TestContext.CancellationToken);

            var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
            Assert.AreEqual((status, failure.Code), (response.StatusCode, GetCode(body)));
            Assert.DoesNotContain("secret", body);
        }

        // The text of the trainer can have anything, so it is only in the training.
        Assert.IsFalse(host.Log.Events.Any(entry =>
            $"{entry.RenderMessage(null)} {entry.Exception}".Contains("secret of the trainer", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ModelInUseNamesWhatUsesIt()
    {
        var trainings = new FakeTrainings { Failure = new ModelInUseException(7, [3, 4], ["Large", "Small"], ["Next"]) };
        await using var host = new SeriesApi(trainings.Register);

        using var response = await host.SendAsync(HttpMethod.Delete, $"{Path}/7", null, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        var problem = JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.AreEqual("ModelInUse", problem.GetProperty("code").GetString());
        Assert.AreEqual("[3,4]", problem.GetProperty("seriesIds").GetRawText());
        Assert.AreEqual("""["Large","Small"]""", problem.GetProperty("presetNames").GetRawText());
        Assert.AreEqual("""["Next"]""", problem.GetProperty("trainingNames").GetRawText());
    }

    [TestMethod]
    [DataRow(true, true, "Healthy")]
    [DataRow(true, false, "Healthy")]
    [DataRow(false, false, "Unhealthy")]
    public async Task HealthOfTheTrainerIsAlwaysAnAnswer(bool isReachable, bool isBusy, string status)
    {
        await using var host = new SeriesApi(services => services.AddSingleton<ITrainer>(
            new FakeTrainer(new TrainerStatus(isReachable, isBusy))));

        Assert.AreEqual(
            $$"""{"status":"{{status}}"}""", await host.GetAsync("/api/health/trainer", TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("GET", Path)]
    [DataRow("GET", Path + "/7")]
    [DataRow("DELETE", Path + "/7")]
    [DataRow("GET", "/api/models")]
    public async Task WithoutADatabaseTheAnswerIsNotReady(string method, string path)
    {
        await using var host = new SeriesApi();

        await host.AssertFailedAsync(
            new HttpMethod(method), path, null, HttpStatusCode.ServiceUnavailable, "DatabaseNotReady", TestContext.CancellationToken);
    }

    /// <summary>Only with a model a live run needs the database.</summary>
    [TestMethod]
    public async Task LiveRunWithAModelNeedsTheDatabase()
    {
        await using var host = new SeriesApi();

        await host.AssertFailedAsync(
            HttpMethod.Post,
            "/api/live-runs",
            Json("""{"brain":"TrainedModel","modelId":1}"""),
            HttpStatusCode.ServiceUnavailable,
            "DatabaseNotReady",
            TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow(""","visionRadius":5""", false)]
    public async Task SeriesWithAModelTellsWhetherItHasARadius(string radius, bool usesRadiusOfModel)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            HttpMethod.Post,
            "/api/series",
            Json($$"""{"episodes":1,"seed":1,"brain":"trainedmodel","modelId":3{{radius}}}"""),
            TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual(
            new StartSeriesCommand(
                new SeriesSettings { Episodes = 1, ActorBrain = BrainKind.TrainedModel, ModelId = 3, EnemyAmount = EnemyAmount.Fixed(0) },
                1,
                null,
                UseRadiusOfModel: usesRadiusOfModel),
            host.Commands.Started);
    }

    /// <summary>Decision of the user for spec 0014: nothing of the request is lost or changed.</summary>
    [TestMethod]
    public async Task EverySettingOfAHeroAgainstEnemiesArrivesInTheCommand()
    {
        var started = await StartAsync(
            """
            {"learns":"hero","blockSharePercent":11,"actorSpeed":4,"visionRadius":6,
             "enemies":{"count":3,"distance":7,"speed":5,"visionRadius":-1,"brain":"TrainedModel","modelId":9},
             "exitReward":2.25,"caughtPenalty":-3.5,"penalty":-0.75,"wallPenalty":-1,"thresholdPercent":41,"seed":8,
             "stages":[{"width":10,"height":12,"episodes":101,"maxTurns":51,"withEnemies":false},
                       {"width":20,"height":14,"episodes":102,"maxTurns":52,"withEnemies":true},{"width":30,"height":10}]}
            """);

        Assert.AreEqual(
            new TrainingSettings
            {
                Learns = LearningMode.Hero,
                BlockSharePercent = 11,
                ActorSpeed = 4,
                VisionRadius = 6,
                Enemies = new TrainingEnemySettings
                {
                    Amount = EnemyAmount.Fixed(3), Distance = 7, Speed = 5, VisionRadius = -1, Brain = BrainKind.TrainedModel, ModelId = 9,
                },
                ExitReward = 2.25m,
                CaughtPenalty = -3.5m,
                Penalty = -0.75m,
                WallPenalty = -1,
                ThresholdPercent = 41,
            },
            started.Settings);
        Assert.AreEqual((8L, false), (started.Seed, started.UseRadiusOfModel));
        Assert.AreSequenceEqual([new(10, 12, 101, 51), new(20, 14, 102, 52, WithEnemies: true)], started.Stages!.Take(2));

        // The omitted mark is that the training has enemies.
        Assert.AreEqual(
            new TrainingStageSettings(
                30,
                10,
                10_000,
                ProposedStages.GetDefaultTurns(30, 10, started.Settings, withEnemies: true, givenCount: null),
                WithEnemies: true),
            started.Stages![2]);
    }

    [TestMethod]
    public async Task EverySettingOfLearningEnemiesArrivesInTheCommand()
    {
        var started = await StartAsync(
            """
            {"learns":"Enemies","blockSharePercent":12,"actorSpeed":2,"visionRadius":-1,"brain":"trainedmodel","modelId":9,
             "enemies":{"count":4,"distance":6,"speed":3,"visionRadius":8},
             "enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.5,"penalty":-0.45,"wallPenalty":-0.005},"thresholdPercent":42,
             "stages":[{"width":20,"height":14,"episodes":102,"maxTurns":52}]}
            """);

        Assert.AreEqual(
            new TrainingSettings
            {
                Learns = LearningMode.Enemies,
                BlockSharePercent = 12,
                ActorSpeed = 2,
                VisionRadius = -1,
                ActorBrain = BrainKind.TrainedModel,
                ModelId = 9,
                Enemies = new TrainingEnemySettings { Amount = EnemyAmount.Fixed(4), Distance = 6, Speed = 3, VisionRadius = 8 },
                ExitReward = null,
                CaughtPenalty = null,
                Penalty = null,
                WallPenalty = null,
                EnemyRewards = new EnemyRewardSettings
                {
                    CatchReward = 1.5m, CatchBonus = 0.35m, ExitPenalty = -2.5m, Penalty = -0.45m, WallPenalty = -0.005m,
                },
                ThresholdPercent = 42,
            },
            started.Settings);
        Assert.IsFalse(started.UseRadiusOfModel);
        Assert.AreSequenceEqual([new(20, 14, 102, 52, WithEnemies: true)], started.Stages!);
    }

    [TestMethod]
    [DataRow("\"bothInTurns\",\"learningsPerPhase\":7", LearningMode.BothInTurns, 7)]
    [DataRow("\"bothAtOnce\"", LearningMode.BothAtOnce, null)]
    public async Task EverySettingOfBothSidesArrivesInTheCommand(string learns, LearningMode mode, int? learningsPerPhase)
    {
        var started = await StartAsync(
            $$"""
            {"learns":{{learns}},"blockSharePercent":12,"actorSpeed":2,"visionRadius":4,
             "enemies":{"count":4,"distance":6,"speed":3,"visionRadius":8},"exitReward":2.25,"caughtPenalty":-3.5,"penalty":-0.75,
             "wallPenalty":-0.0001,"enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.5,"penalty":-0.45,"wallPenalty":-0.005},
             "stages":[{"width":20,"height":14,"episodes":102,"maxTurns":52}]}
            """);

        Assert.AreEqual(
            new TrainingSettings
            {
                Learns = mode,
                LearningsPerPhase = learningsPerPhase,
                BlockSharePercent = 12,
                ActorSpeed = 2,
                VisionRadius = 4,
                Enemies = new TrainingEnemySettings { Amount = EnemyAmount.Fixed(4), Distance = 6, Speed = 3, VisionRadius = 8 },
                ExitReward = 2.25m,
                CaughtPenalty = -3.5m,
                Penalty = -0.75m,
                WallPenalty = -0.0001m,
                EnemyRewards = new EnemyRewardSettings
                {
                    CatchReward = 1.5m, CatchBonus = 0.35m, ExitPenalty = -2.5m, Penalty = -0.45m, WallPenalty = -0.005m,
                },
                ThresholdPercent = null,
            },
            started.Settings);
        Assert.AreSequenceEqual([new(20, 14, 102, 52, WithEnemies: true)], started.Stages!);
    }

    [TestMethod]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":2}}""", "BothInTurns")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":2}}""", "BothAtOnce")]
    [DataRow("""{"enemies":{"count":2}}""", "Hero")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":2}}""", "Enemies")]
    [DataRow("""{"learns":"enemies","enemies":{"count":2},"enemyRewards":{}}""", "Enemies")]
    public async Task OmittedSettingsGetTheDefaultsOfTheirMode(string body, string mode)
    {
        var started = await StartAsync(body);

        Assert.AreEqual(
            new StartTrainingCommand(TrainingDefaults.Get(Enum.Parse<LearningMode>(mode), 2), started.Seed), started);
    }

    [TestMethod]
    [DataRow("""{"enemies":{"count":1,"brain":"TrainedModel","modelId":3}}""", true)]
    [DataRow("""{"enemies":{"count":1,"brain":"TrainedModel","modelId":3,"visionRadius":5}}""", false)]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"brain":"TrainedModel","modelId":3}""", true)]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"brain":"TrainedModel","modelId":3,"visionRadius":5}""", false)]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1}}""", false)]
    public async Task TrainingAgainstAModelTellsWhetherItHasARadius(string body, bool usesRadiusOfModel) =>
        Assert.AreEqual(usesRadiusOfModel, (await StartAsync(body)).UseRadiusOfModel);

    /// <summary>A value without meaning is refused also when it is the default.</summary>
    [TestMethod]
    [DataRow("""{"learns":"Joint"}""", "learns")]
    [DataRow("""{"learns":"Both"}""", "learns")]
    [DataRow("""{"learns":"0"}""", "learns")]
    [DataRow("""{"learns":"4","enemies":{"count":1}}""", "learns")]
    [DataRow("""{"learns":"BothAtOnce"}""", "enemies.count")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":1},"learningsPerPhase":3}""", "learningsPerPhase")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":1,"brain":"TrainedModel","modelId":3},"brain":"GoRight","thresholdPercent":30}""",
        "brain", "enemies.brain", "enemies.modelId", "thresholdPercent")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":1,"visionRadius":11},"visionRadius":11}""", "enemies.visionRadius", "visionRadius")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":1},"stages":[{"width":10,"height":10,"withEnemies":false}]}""",
        "stages[0].withEnemies")]
    [DataRow("""{"learns":"BothInTurns"}""", "enemies.count")]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":1},"learningsPerPhase":0}""", "learningsPerPhase")]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":1},"learningsPerPhase":101}""", "learningsPerPhase")]
    [DataRow("""{"enemies":{"count":1},"learningsPerPhase":3}""", "learningsPerPhase")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"learningsPerPhase":3}""", "learningsPerPhase")]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":1,"brain":"TrainedModel","modelId":3},"brain":"GoRight","thresholdPercent":30}""",
        "brain", "enemies.brain", "enemies.modelId", "thresholdPercent")]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":1,"visionRadius":11},"visionRadius":11}""", "enemies.visionRadius", "visionRadius")]
    [DataRow("""{"learns":"BothInTurns","enemies":{"count":1},"stages":[{"width":10,"height":10,"withEnemies":false}]}""",
        "stages[0].withEnemies")]
    [DataRow("""{"caughtPenalty":-1}""", "caughtPenalty")]
    [DataRow("""{"brain":"GoRight"}""", "brain")]
    [DataRow("""{"brain":"TrainedModel","modelId":3}""", "brain", "modelId")]
    [DataRow("""{"enemyRewards":{}}""", "enemyRewards")]
    [DataRow("""{"enemies":{"count":1},"brain":"GoRight","enemyRewards":{"catchReward":1}}""", "brain", "enemyRewards")]
    [DataRow("""{"learns":"Enemies"}""", "enemies.count")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":0}}""", "enemies.count")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1,"brain":"Chaser"},"exitReward":1,"caughtPenalty":-1,"penalty":-1}""",
        "caughtPenalty", "enemies.brain", "exitReward", "penalty")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1,"brain":"TrainedModel","modelId":3}}""", "enemies.brain", "enemies.modelId")]
    [DataRow("""{"enemies":{"count":1,"brain":"TrainedModel"}}""", "enemies.modelId")]
    [DataRow("""{"enemies":{"count":1,"brain":"GoRight"}}""", "enemies.brain")]
    [DataRow("""{"enemies":{"count":51,"distance":101,"speed":11,"visionRadius":101}}""",
        "enemies.count", "enemies.distance", "enemies.speed", "enemies.visionRadius")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1,"visionRadius":0}}""", "enemies.visionRadius")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1,"visionRadius":11}}""", "enemies.visionRadius")]
    [DataRow("""{"enemies":{"count":1},"visionRadius":11}""", "visionRadius")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"visionRadius":101}""", "visionRadius")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"brain":"Chaser"}""", "brain")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"enemyRewards":{"catchReward":0,"catchBonus":-0.1,"exitPenalty":1,"penalty":0.001}}""",
        "enemyRewards.catchBonus", "enemyRewards.catchReward", "enemyRewards.exitPenalty", "enemyRewards.penalty")]
    [DataRow("""{"enemies":{"count":1},"caughtPenalty":0.5}""", "caughtPenalty")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"wallPenalty":0}""", "wallPenalty")]
    [DataRow("""{"enemies":{"count":1},"enemyRewards":{"wallPenalty":0}}""", "enemyRewards")]
    [DataRow("""{"learns":"BothAtOnce","enemies":{"count":1},"wallPenalty":-1.0001,"enemyRewards":{"wallPenalty":-0.00001}}""",
        "enemyRewards.wallPenalty", "wallPenalty")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"enemyRewards":{"wallPenalty":0.1}}""", "enemyRewards.wallPenalty")]
    [DataRow("""{"stages":[{"width":10,"height":10,"withEnemies":true}]}""", "stages[0].withEnemies")]
    [DataRow("""{"learns":"Enemies","enemies":{"count":1},"stages":[{"width":10,"height":10},{"width":10,"height":10,"withEnemies":false}]}""",
        "stages[1].withEnemies")]
    [DataRow("""{"enemies":{"count":1},"stages":[{"width":10,"height":10,"withEnemies":false}]}""", "stages")]
    [DataRow("""{"enemies":{"count":1,"distance":30}}""", "enemies.distance")]
    [DataRow("""{"enemies":{"count":1,"distance":10},"stages":[{"width":10,"height":10},{"width":20,"height":10}]}""",
        "enemies.distance")]
    // 2,500 turns of a hero with the speed 3 and of 20 enemies with the speed 2 would be 107,500 steps.
    [DataRow("""{"enemies":{"count":20},"stages":[{"width":10,"height":10,"maxTurns":2500}]}""", "stages[0].maxTurns")]
    // The learning enemies have 20,001 steps.
    [DataRow("""{"learns":"Enemies","actorSpeed":1,"enemies":{"count":1,"speed":3},"stages":[{"width":10,"height":10,"maxTurns":6667}]}""",
        "stages[0].maxTurns")]
    public Task StartWithEnemiesRejectsWhatIsWrongOrHasNoMeaning(string body, params string[] fields) =>
        StartRejectsABodyThatIsNotValid(body, fields);

    [TestMethod]
    // A stage without enemies counts neither for the distance nor for the steps of the enemies.
    [DataRow("""
        {"enemies":{"count":20,"distance":10},"stages":[{"width":10,"height":10,"maxTurns":2500,"withEnemies":false},{"width":11,"height":10}]}
        """)]
    // The speed of the opponent does not count for the 20,000.
    [DataRow("""{"learns":"Enemies","actorSpeed":10,"enemies":{"count":1,"speed":1},"stages":[{"width":10,"height":10,"maxTurns":9000}]}""")]
    // Without enemies their settings have no effect.
    [DataRow("""{"enemies":{"count":0,"distance":100,"speed":9,"brain":"Random"}}""")]
    public async Task WhatConcernsNoEnemyIsNoError(string body) => await StartAsync(body);

    [TestMethod]
    public async Task AnswerHasEverythingOfATrainingOfTheHeroAgainstAModel()
    {
        using var training = await GetAsync(Failed with
        {
            Settings = TrainingDefaults.Get(LearningMode.Hero, 3) with
            {
                Enemies = new TrainingEnemySettings
                {
                    Amount = EnemyAmount.Fixed(3), Distance = 7, Speed = 5, VisionRadius = -1, Brain = BrainKind.TrainedModel, ModelId = 9,
                },
                CaughtPenalty = -3.50m,
                WallPenalty = -0.0050m,
                ThresholdPercent = 41,
            },
            Stages =
            [
                Failed.Stages[0] with { StepsPerGame = null },
                Failed.Stages[0] with
                {
                    Number = 2, Settings = new TrainingStageSettings(20, 10, 100, 50, WithEnemies: true), CaughtRate = 0.5,
                },
            ],
            OpponentModel = new UsedModel("Hunter", IsDeleted: true),
        });

        var root = training.RootElement;
        Assert.AreEqual(
            """[{"side":"Hero","learnings":3,"hasUsableModel":false,"seesEnemies":true}]""", root.GetProperty("sides").GetRawText());
        Assert.AreEqual(
            """{"way":"FixedNumber","value":null,"count":3,"distance":7,"speed":5,"visionRadius":-1,"brain":"TrainedModel","modelId":9,"modelName":"Hunter","modelDeleted":true}""",
            root.GetProperty("enemies").GetRawText());
        Assert.AreEqual(
            ("Hero", "-3.5", "-0.005", "41", "null", "false"),
            (root.GetProperty("learns").GetString(), GetRaw("caughtPenalty"), GetRaw("wallPenalty"), GetRaw("thresholdPercent"), GetRaw("modelName"),
                GetRaw("modelDeleted")));
        // The threshold of a stage without enemies is not the one of the training.
        Assert.AreSequenceEqual(
            [("False", "80", "0"), ("True", "41", "0.5")],
            root.GetProperty("stages").EnumerateArray().Select(stage => (
                stage.GetProperty("withEnemies").ToString(),
                stage.GetProperty("thresholdPercent").GetRawText(),
                stage.GetProperty("caughtRate").GetRawText())));

        string GetRaw(string name) => root.GetProperty(name).GetRawText();
    }

    [TestMethod]
    public async Task AnswerHasEverythingOfATrainingOfTheEnemies()
    {
        using var training = await GetAsync(Failed with
        {
            Settings = TrainingDefaults.Get(LearningMode.Enemies, 2) with
            {
                ActorBrain = BrainKind.TrainedModel,
                ModelId = 9,
                EnemyRewards = new EnemyRewardSettings { CatchReward = 1.50m, CatchBonus = 0.35m, ExitPenalty = -2, Penalty = -0.45m, WallPenalty = -0.0005m },
            },
            Sides = [new LearningSideProgress(ActorSide.Enemy, 5, HasUsableModel: true)],
            OpponentModel = new UsedModel("Runner", IsDeleted: false),
        });

        var root = training.RootElement;
        string[] names =
        [
            "learns", "brain", "modelId", "modelName", "modelDeleted", "exitReward", "caughtPenalty", "penalty", "wallPenalty",
            "enemyRewards", "sides", "enemies",
        ];
        string[] expected =
        [
            "\"Enemies\"", "\"TrainedModel\"", "9", "\"Runner\"", "false", "null", "null", "null", "null",
            """{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2,"penalty":-0.45,"wallPenalty":-0.0005}""",
            """[{"side":"Enemy","learnings":5,"hasUsableModel":true,"seesEnemies":true}]""",
            """{"way":"FixedNumber","value":null,"count":2,"distance":5,"speed":2,"visionRadius":5,"brain":null,"modelId":null,"modelName":null,"modelDeleted":false}""",
        ];
        Assert.AreSequenceEqual(expected, names.Select(name => root.GetProperty(name).GetRawText()));
    }

    [TestMethod]
    [DataRow(LearningMode.BothInTurns, 7, "7")]
    [DataRow(LearningMode.BothAtOnce, null, "null")]
    public async Task AnswerHasBothSidesOfAJointTraining(LearningMode mode, int? learningsPerPhase, string expected)
    {
        using var training = await GetAsync(Failed with
        {
            Settings = TrainingDefaults.Get(mode, 2) with { LearningsPerPhase = learningsPerPhase },
            Sides =
            [
                new LearningSideProgress(ActorSide.Hero, 14, HasUsableModel: true),
                new LearningSideProgress(ActorSide.Enemy, 9, HasUsableModel: false),
            ],
            Stages = [Failed.Stages[0] with { State = TrainingStageState.Finished }],
        });

        var root = training.RootElement;
        Assert.AreEqual(
            (mode.ToString(), expected, "null", "null"),
            (root.GetProperty("learns").GetString(), root.GetProperty("learningsPerPhase").GetRawText(),
                root.GetProperty("thresholdPercent").GetRawText(), root.GetProperty("brain").GetRawText()));
        Assert.AreEqual(
            """
            [{"side":"Hero","learnings":14,"hasUsableModel":true,"seesEnemies":true},{"side":"Enemy","learnings":9,"hasUsableModel":false,"seesEnemies":true}]
            """,
            root.GetProperty("sides").GetRawText());
        var stage = root.GetProperty("stages")[0];
        Assert.AreEqual(
            ("Finished", "null"), (stage.GetProperty("state").GetString(), stage.GetProperty("thresholdPercent").GetRawText()));
    }

    /// <summary>AC-26: the proposal and a start without a list are the same calculation, for the default size.</summary>
    [TestMethod]
    [DataRow("actorSpeed=3&learns=Hero&enemyCount=2&enemySpeed=4&enemyDistance=6", "Hero", 2, 4, 6)]
    [DataRow("actorSpeed=3&learns=enemies&enemyCount=5&enemySpeed=1&enemyDistance=9", "Enemies", 5, 1, 9)]
    [DataRow("actorSpeed=3&learns=bothinturns&enemyCount=5&enemySpeed=1&enemyDistance=9", "BothInTurns", 5, 1, 9)]
    [DataRow("actorSpeed=3&learns=bothatonce&enemyCount=5&enemySpeed=1&enemyDistance=9", "BothAtOnce", 5, 1, 9)]
    [DataRow("actorSpeed=3&enemyCount=1", "Hero", 1, 2, 5)]
    public async Task ProposalUsesEveryInput(string query, string mode, int count, int speed, int distance)
    {
        await using var host = new SeriesApi();
        var defaults = TrainingDefaults.Get(Enum.Parse<LearningMode>(mode), count);
        var expected = ProposedStages.Create(
            30, 30, defaults with { Enemies = defaults.Enemies with { Speed = speed, Distance = distance } });

        using var answer = JsonDocument.Parse(await host.GetAsync(
            $"{Path}/proposed-stages?width=30&height=30&{query}", TestContext.CancellationToken));

        Assert.AreSequenceEqual(
            expected,
            answer.RootElement.EnumerateArray().Select(stage => new TrainingStageSettings(
                stage.GetProperty("width").GetInt32(),
                stage.GetProperty("height").GetInt32(),
                stage.GetProperty("episodes").GetInt32(),
                stage.GetProperty("maxTurns").GetInt32(),
                stage.GetProperty("withEnemies").GetBoolean())));
        Assert.IsTrue(expected.Any(stage => stage.WithEnemies));
    }

    private async Task<StartTrainingCommand> StartAsync(string body)
    {
        var trainings = new FakeTrainings();
        await using var host = new SeriesApi(trainings.Register);
        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        return trainings.Started!;
    }

    private async Task<JsonDocument> GetAsync(TrainingProgress training)
    {
        await using var host = new SeriesApi(new FakeTrainings { Training = training }.Register);
        return JsonDocument.Parse(await host.GetAsync($"{Path}/7", TestContext.CancellationToken));
    }

    private static string? GetCode(string body) => JsonElement.Parse(body).GetProperty("code").GetString();

    private sealed class FakeTrainings
        : IStartTraining, IRenameTraining, ICancelTraining, IGetTraining, IListTrainings, IGetTrainingPoints, IListModels
    {
        public (long Id, int After)? AskedPoints { get; private set; }

        public StartTrainingCommand? Started { get; private set; }

        public (long, string)? Renamed { get; private set; }

        public long? Cancelled { get; private set; }

        public (int Skip, int Take)? Page { get; private set; }

        public bool Creates { get; init; } = true;

        /// <summary>Thrown by the commands when it is set.</summary>
        public Exception? Failure { get; set; }

        /// <summary>What the answer of one training is made from.</summary>
        public TrainingProgress Training { get; init; } = Failed;

        public void Register(IServiceCollection services) => services
            .AddSingleton<IStartTraining>(this)
            .AddSingleton<IRenameTraining>(this)
            .AddSingleton<ICancelTraining>(this)
            .AddSingleton<IGetTraining>(this)
            .AddSingleton<IListTrainings>(this)
            .AddSingleton<IGetTrainingPoints>(this)
            .AddSingleton<IListModels>(this);

        public Task<StartedTraining> ExecuteAsync(StartTrainingCommand command, CancellationToken cancellationToken)
        {
            Started = command;
            return Failure is null
                ? Task.FromResult(new StartedTraining(7, "Mine", command.Seed, Creates))
                : Task.FromException<StartedTraining>(Failure);
        }

        public Task ExecuteAsync(long id, string name, CancellationToken cancellationToken)
        {
            Renamed = (id, name);
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }

        Task ICancelTraining.ExecuteAsync(long id, CancellationToken cancellationToken)
        {
            Cancelled = id;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }

        Task<TrainingProgress> IGetTraining.ExecuteAsync(long id, CancellationToken cancellationToken) => Task.FromResult(Training);

        public Task<TrainingList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
        {
            Page = (skip, take);
            return Task.FromResult(new TrainingList(
                [
                    new TrainingSummary
                    {
                        Id = 8,
                        Name = "Next",
                        Experiment = new TrainingExperiment(3, "Exits", 2),
                        State = TrainingState.Queued,
                        Settings = new TrainingSettings(),
                        CurrentStage = null,
                        Created = Time,
                        RunningSeconds = 0,
                        Points = 4,
                        Queue = new QueuePlace(2, new QueueHolder(QueueItemKind.Series, 3, null, QueueHolderState.Interrupted)),
                    },
                ],
                9));
        }

        public Task<IReadOnlyList<TrainingPointFigures>> ExecuteAsync(long id, int after, CancellationToken cancellationToken)
        {
            AskedPoints = (id, after);
            return Failure is not null
                ? Task.FromException<IReadOnlyList<TrainingPointFigures>>(Failure)
                : Task.FromResult<IReadOnlyList<TrainingPointFigures>>(
                [
                    new TrainingPointFigures
                    {
                        Number = 3,
                        Stage = 2,
                        RunningMilliseconds = 61_234,
                        TotalEpisodes = 5_000_000_000,
                        TotalSteps = 70_000_000_000,
                        Episodes = 10,
                        Exits = 3,
                        Catches = 5,
                        TurnLimits = 2,
                        Steps = 140,
                        Collisions = new CollisionSums(5_000_000_000, 1, 6_000_000_000, 7),
                        Sides =
                        [
                            new PointSideFigures(ActorSide.Hero, -1.5, 10, 0.625, null),
                            new PointSideFigures(ActorSide.Enemy, 0, 0, 0, -3),
                        ],
                    },
                ]);
        }

        public Task<IReadOnlyList<ModelSummary>> ExecuteAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ModelSummary>>([new ModelSummary(7, "Mine", ActorSide.Hero, 5, SeesEnemies: false, TrainingFailed: true)]);
    }

    private sealed class FakeTrainer(TrainerStatus status) : ITrainer
    {
        public Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken) => Task.FromResult(status);

        public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
