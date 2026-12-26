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
        State = TrainingState.Failed,
        // As the database gives them back.
        Settings = new TrainingSettings { ExitReward = 2.50m, Penalty = -1.00m },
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
                AverageWonSteps = 12.5,
                RunningSeconds = 61,
            },
        ],
        Trainer = new TrainerStarted(
            new Dictionary<string, string> { ["batch_size"] = "256" }, new Dictionary<string, string> { ["torch"] = "2.16.0" }),
        Created = Time,
        Started = Time,
        Ended = Time,
        RunningSeconds = 61,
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
            {"id":7,"name":"Mine","state":"Failed","blockSharePercent":20,"actorSpeed":3,"visionRadius":5,
            "exitReward":2.5,"penalty":-1,"thresholdPercent":80,"seed":-5,
            "stages":[{"number":1,"width":10,"height":20,"episodesToPlay":100,"maxTurns":200,"games":8,"stepsPerGame":2048,"state":"Running",
            "episodes":120,"foundExitRate":0.25,"averageWonSteps":12.5,"runningSeconds":61}],
            "learningParameters":{"batch_size":"256"},"versions":{"torch":"2.16.0"},
            "created":"2026-12-22T10:00:00+00:00","started":"2026-12-22T10:00:00+00:00","ended":"2026-12-22T10:00:00+00:00",
            "runningSeconds":61,"thresholdNotReached":false,
            "failure":{"code":"TrainerFailed","time":"2026-12-22T10:00:00+00:00","stage":1,"episodes":120,
            "traceId":"0123456789abcdef0123456789abcdef","trainerText":"<b>text</b>"},
            "hasUsableModel":false,"queue":null}
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}/7", TestContext.CancellationToken));
        Assert.AreEqual(
            """
            {"items":[{"id":8,"name":"Next","state":"Queued","currentStage":null,"created":"2026-12-22T10:00:00+00:00",
            "runningSeconds":0,"queue":{"before":2,"heldBy":{"kind":"Series","id":3,"name":null,"state":"Interrupted"}}}],"total":9}
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}?skip=1&take=2", TestContext.CancellationToken));
        Assert.AreEqual((1, 2), trainings.Page);
        Assert.AreEqual(
            """[{"id":7,"name":"Mine","visionRadius":5,"trainingFailed":true}]""",
            await host.GetAsync("/api/models", TestContext.CancellationToken));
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
            {"name":"x","blockSharePercent":50,"actorSpeed":10,"visionRadius":10,"exitReward":100,"penalty":-99.990,
             "thresholdPercent":100,"seed":3,"stages":[{"width":10,"height":20,"episodes":100,"maxTurns":2000},{"width":20,"height":10},{"width":150,"height":10}]}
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
    [DataRow("""{"name":""}""", "name")]
    [DataRow("""{"name":"x "}""", "name")]
    [DataRow("""{"name":"123456789012345678901234567890123456789012345678901"}""", "name")]
    [DataRow("""{"stages":[]}""", "stages")]
    [DataRow("""{"stages":[{},{},{},{},{},{},{},{},{},{},{}]}""", "stages")]
    [DataRow("""{"stages":[null]}""", "stages[0]")]
    [DataRow("""{"stages":[{}]}""", "stages[0].height", "stages[0].width")]
    [DataRow("""{"stages":[{"width":9,"height":10},{"width":151,"height":101},{"width":10,"height":9}]}""",
        "stages[0].width", "stages[1].height", "stages[1].width", "stages[2].height")]
    [DataRow("""{"actorSpeed":0,"stages":[{"width":150,"height":10}]}""", "actorSpeed")]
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

    [TestMethod]
    public async Task StagesAreProposedWithoutADatabase()
    {
        await using var host = new SeriesApi();

        Assert.AreEqual(
            """
            [{"width":38,"height":25,"episodes":10000,"maxTurns":760},{"width":75,"height":50,"episodes":10000,"maxTurns":1500},
            {"width":113,"height":75,"episodes":10000,"maxTurns":2000},{"width":150,"height":100,"episodes":10000,"maxTurns":2000}]
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}/proposed-stages?width=150&height=100&actorSpeed=10", TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("", "actorSpeed", "height", "width")]
    [DataRow("?width=9&height=101&actorSpeed=0", "actorSpeed", "height", "width")]
    [DataRow("?width=151&height=9&actorSpeed=11", "actorSpeed", "height", "width")]
    [DataRow("?width=x&height=10&actorSpeed=1", "width")]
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
        var trainings = new FakeTrainings { Failure = new ModelInUseException(7, [3, 4], ["Large", "Small"], []) };
        await using var host = new SeriesApi(trainings.Register);

        using var response = await host.SendAsync(HttpMethod.Delete, $"{Path}/7", null, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        var problem = JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.AreEqual("ModelInUse", problem.GetProperty("code").GetString());
        Assert.AreEqual("[3,4]", problem.GetProperty("seriesIds").GetRawText());
        Assert.AreEqual("""["Large","Small"]""", problem.GetProperty("presetNames").GetRawText());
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
                new SeriesSettings { Episodes = 1, ActorBrain = BrainKind.TrainedModel, ModelId = 3 },
                1,
                null,
                UseRadiusOfModel: usesRadiusOfModel),
            host.Commands.Started);
    }

    private static string? GetCode(string body) => JsonElement.Parse(body).GetProperty("code").GetString();

    private sealed class FakeTrainings
        : IStartTraining, IRenameTraining, ICancelTraining, IGetTraining, IListTrainings, IListModels
    {
        public StartTrainingCommand? Started { get; private set; }

        public (long, string)? Renamed { get; private set; }

        public long? Cancelled { get; private set; }

        public (int Skip, int Take)? Page { get; private set; }

        public bool Creates { get; init; } = true;

        /// <summary>Thrown by the commands when it is set.</summary>
        public Exception? Failure { get; set; }

        public void Register(IServiceCollection services) => services
            .AddSingleton<IStartTraining>(this)
            .AddSingleton<IRenameTraining>(this)
            .AddSingleton<ICancelTraining>(this)
            .AddSingleton<IGetTraining>(this)
            .AddSingleton<IListTrainings>(this)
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

        Task<TrainingProgress> IGetTraining.ExecuteAsync(long id, CancellationToken cancellationToken) => Task.FromResult(Failed);

        public Task<TrainingList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
        {
            Page = (skip, take);
            return Task.FromResult(new TrainingList(
                [
                    new TrainingSummary
                    {
                        Id = 8,
                        Name = "Next",
                        State = TrainingState.Queued,
                        CurrentStage = null,
                        Created = Time,
                        RunningSeconds = 0,
                        Queue = new QueuePlace(2, new QueueHolder(QueueItemKind.Series, 3, null, QueueHolderState.Interrupted)),
                    },
                ],
                9));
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
