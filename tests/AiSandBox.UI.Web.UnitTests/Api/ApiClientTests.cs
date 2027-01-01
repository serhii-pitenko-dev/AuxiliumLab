using System.Net;
using System.Text;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.UnitTests.Api;

[TestClass]
public sealed class ApiClientTests
{
    private const string TraceId = "0af7651916cd43dd8448eb211c80319c";

    private static readonly Guid LiveRun = Guid.Parse("11111111-2222-3333-4444-555555555555");

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ProblemWithCodeBecomesApiExceptionWithCodeAndTraceIdOfLog()
    {
        var client = CreateClient(_ => Answer(
            HttpStatusCode.Conflict,
            $$"""{"title":"Conflict","status":409,"code":"SeriesStateConflict","traceId":"00-{{TraceId}}-b7ad6b7169203331-01"}"""));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.StopSeriesAsync(16, TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.SeriesStateConflict, exception.Code);
        Assert.AreEqual(409, exception.Status);
        Assert.AreEqual(TraceId, exception.TraceId);
        Assert.IsEmpty(exception.FieldErrors);
    }

    [TestMethod]
    public async Task FieldErrorsReachTheCaller()
    {
        var client = CreateClient(_ => Answer(
            HttpStatusCode.BadRequest,
            """{"code":"ValidationFailed","errors":{"threads":["Too many.","Really."],"recording.stepsFrom":["Too small."]}}"""));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.ResumeSeriesAsync(16, 99, TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.ValidationFailed, exception.Code);
        Assert.AreEqual("Too many. Really.", exception.GetFieldError("threads"));
        Assert.AreEqual("Too small.", exception.GetFieldError("recording.stepsFrom"));
        Assert.IsNull(exception.GetFieldError("seed"));
    }

    [TestMethod]
    public async Task UsersOfAModelReachTheCaller()
    {
        var client = CreateClient(_ => Answer(
            HttpStatusCode.Conflict,
            """{"status":409,"code":"ModelInUse","seriesIds":[16,9007199254740993],"presetNames":["Mine","Big"],"trainingNames":["Next"]}"""));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.CancelTrainingAsync(3, TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.ModelInUse, exception.Code);
        Assert.AreSequenceEqual([16, 9_007_199_254_740_993], exception.SeriesIds);
        Assert.AreSequenceEqual(["Mine", "Big"], exception.PresetNames);
        Assert.AreSequenceEqual(["Next"], exception.TrainingNames);
    }

    [TestMethod]
    public async Task UsersOfEveryVariantReachTheCaller()
    {
        var client = CreateClient(_ => Answer(
            HttpStatusCode.Conflict,
            """
            {"status":409,"code":"ExperimentInUse","variants":[
              {"trainingId":12,"variant":1,"name":"Exits v1","seriesIds":[3],"presetNames":["Large"],"trainingNames":[]},
              {"trainingId":14,"variant":3,"name":"Exits v3","seriesIds":[],"presetNames":[],"trainingNames":["Next"]}]}
            """));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.DeleteExperimentAsync(7, TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.ExperimentInUse, exception.Code);
        Assert.AreSequenceEqual(
            [(12L, 1, "Exits v1"), (14L, 3, "Exits v3")],
            exception.Variants.Select(variant => (variant.TrainingId, variant.Variant, variant.Name)));
        Assert.AreSequenceEqual([3L], exception.Variants[0].SeriesIds);
        Assert.AreSequenceEqual(["Large"], exception.Variants[0].PresetNames);
        Assert.AreSequenceEqual(["Next"], exception.Variants[1].TrainingNames);
        Assert.IsNull(exception.TakenExperimentName);
    }

    [TestMethod]
    public async Task TakenNameOfAnExperimentReachesTheCaller()
    {
        var client = CreateClient(_ => Answer(
            HttpStatusCode.Conflict,
            """{"status":409,"code":"ExperimentNameTaken","name":"Exits v2","isOfTraining":true}"""));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.StartExperimentAsync(new StartExperimentDto(), "key", TestContext.CancellationToken));

        Assert.AreEqual(new TakenExperimentName("Exits v2", IsOfTraining: true), exception.TakenExperimentName);
    }

    [TestMethod]
    public async Task StartOfAnExperimentSendsItsKeyAndItsRows()
    {
        string? key = null;
        string? body = null;
        var client = CreateClient(request =>
        {
            key = request.Headers.GetValues("Idempotency-Key").Single();
            body = request.Content!.ReadAsStringAsync(TestContext.CancellationToken).GetAwaiter().GetResult();
            return Answer(HttpStatusCode.Created, """{"id":7,"name":"Exits","seed":-9223372036854775808}""");
        });

        var started = await client.StartExperimentAsync(
            new StartExperimentDto
            {
                Variants = 2,
                Settings = [new VaryingSettingDto { Setting = VaryingSettings.VisionRadius, Numbers = [7, null] }],
            },
            "key-1",
            TestContext.CancellationToken);

        Assert.AreEqual(new ExperimentStartedDto(7, "Exits", long.MinValue), started);
        Assert.AreEqual("key-1", key);
        Assert.Contains("\"setting\":\"VisionRadius\",\"numbers\":[7,null]", body!);
    }

    [TestMethod]
    public async Task ProposalIsAskedWithTheGivenInputs()
    {
        List<string> requests = [];
        var client = CreateClient(request =>
        {
            requests.Add(request.RequestUri!.PathAndQuery);
            return Answer(HttpStatusCode.OK, "[]");
        });
        var query = new ProposedStagesQueryDto { Width = 30, Height = 20, ActorSpeed = 3 };

        await client.GetProposedStagesAsync(query, TestContext.CancellationToken);
        await client.GetProposedStagesAsync(
            query with { Learns = "Enemies", EnemyCount = 2, EnemySpeed = 4, EnemyDistance = 6, BlockSharePercent = 35 }, TestContext.CancellationToken);

        Assert.AreSequenceEqual(
            [
                "/api/trainings/proposed-stages?width=30&height=20&actorSpeed=3",
                "/api/trainings/proposed-stages?width=30&height=20&actorSpeed=3"
                    + "&learns=Enemies&enemyCount=2&enemySpeed=4&enemyDistance=6&blockSharePercent=35",
            ],
            requests);
    }

    [TestMethod]
    public async Task StartOfATrainingSendsItsKey()
    {
        HttpRequestMessage? sent = null;
        var client = CreateClient(request =>
        {
            sent = request;
            return Answer(HttpStatusCode.Created, """{"id":3,"name":"Mine","seed":-9223372036854775808}""");
        });

        var started = await client.StartTrainingAsync(
            new StartTrainingDto { Name = "Mine" }, "key-1", TestContext.CancellationToken);

        Assert.AreEqual(new TrainingStartedDto(3, "Mine", long.MinValue), started);
        Assert.AreEqual((HttpMethod.Post, "/api/trainings"), (sent!.Method, sent.RequestUri!.PathAndQuery));
        Assert.AreEqual("key-1", sent.Headers.GetValues("Idempotency-Key").Single());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("<html>Bad gateway</html>")]
    [DataRow("{}")]
    public async Task ErrorThatIsNotOursIsUnexpected(string body)
    {
        var client = CreateClient(_ => Answer(HttpStatusCode.InternalServerError, body));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.GetOptionsAsync(TestContext.CancellationToken));

        Assert.AreEqual(ErrorCodes.Unexpected, exception.Code);
        Assert.AreEqual(500, exception.Status);
        Assert.IsNull(exception.TraceId);
    }

    [TestMethod]
    public async Task LostConnectionIsNoAnswer()
    {
        var client = CreateClient(_ => throw new HttpRequestException("Connection refused"));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.GetOptionsAsync(TestContext.CancellationToken));

        Assert.AreEqual(ApiException.NoAnswer, exception.Code);
        Assert.IsTrue(exception.IsUnavailable);
        Assert.IsTrue(exception.IsUnconfirmed);
    }

    [TestMethod]
    public async Task SuccessThatCannotBeReadIsNoAnswer()
    {
        var client = CreateClient(_ => Answer(HttpStatusCode.Created, """{"id":1"""));

        var exception = await Assert.ThrowsExactlyAsync<ApiException>(
            () => client.StartSeriesAsync(new StartSeriesDto(), "key", TestContext.CancellationToken));

        Assert.AreEqual(ApiException.NoAnswer, exception.Code);
    }

    [TestMethod]
    [DataRow(long.MinValue)]
    [DataRow(long.MaxValue)]
    public async Task StartSendsKeyAndWholeSeedAndReadsWholeSeed(long seed)
    {
        string? key = null;
        string? body = null;
        var client = CreateClient(request =>
        {
            key = request.Headers.GetValues("Idempotency-Key").Single();
            body = request.Content!.ReadAsStringAsync(TestContext.CancellationToken).GetAwaiter().GetResult();
            return Answer(HttpStatusCode.Created, $$"""{"id":7,"seed":{{seed}}}""");
        });

        var started = await client.StartSeriesAsync(
            new StartSeriesDto { Episodes = 5, Seed = seed }, "a-key-1", TestContext.CancellationToken);

        Assert.AreEqual(new SeriesStartedDto(7, seed), started);
        Assert.AreEqual("a-key-1", key);
        Assert.Contains($"\"seed\":{seed}", body!);
    }

    [TestMethod]
    public async Task NoCurrentLiveRunIsNull()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        Assert.IsNull(await client.GetCurrentLiveRunAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task EveryCallHasItsAddress()
    {
        List<string> requests = [];
        var client = CreateClient(request =>
        {
            requests.Add($"{request.Method} {request.RequestUri!.PathAndQuery}");
            return Answer(HttpStatusCode.NotFound, "");
        });
        var token = TestContext.CancellationToken;
        Func<Task>[] calls =
        [
            () => client.GetOptionsAsync(token),
            () => client.GetPresetsAsync(token),
            () => client.SavePresetAsync(new SavePresetDto(), token),
            () => client.DeletePresetAsync(3, token),
            () => client.StartLiveRunAsync(new StartLiveRunDto(), token),
            () => client.GetCurrentLiveRunAsync(token),
            () => client.GetLiveRunAsync(LiveRun, token),
            () => client.GetLiveRunStepsAsync(LiveRun, 101, 50, token),
            () => client.GetLiveRunActorStepsAsync(
                LiveRun, new StepRangeDto { Actor = "7", Before = 101, Take = 50 }, token),
            () => client.GetLiveRunStateAsync(LiveRun, 9, token),
            () => client.StopLiveRunAsync(LiveRun, token),
            () => client.CancelLiveRunAsync(LiveRun, token),
            () => client.SaveLiveRunAsync(LiveRun, token),
            () => client.GetSeriesListAsync(new SeriesFilterDto(), 20, 10, token),
            () => client.GetSeriesListAsync(
                new SeriesFilterDto { Origin = SeriesOrigins.LiveRun, Unfinished = true }, 0, 1, token),
            () => client.GetSeriesAsync(16, token),
            () => client.StartSeriesAsync(new StartSeriesDto(), "key", token),
            () => client.StopSeriesAsync(16, token),
            () => client.StopAllSeriesAsync(token),
            () => client.ResumeSeriesAsync(16, null, token),
            () => client.CancelSeriesAsync(16, token),
            () => client.GetRecordingsAsync(16, 0, 20, token),
            () => client.GetRecordingStepsAsync(16, 4, 1, 100, token),
            () => client.GetRecordingActorStepsAsync(16, 4, new StepRangeDto { Actor = "7", From = 101, Take = 1 }, token),
            () => client.GetRecordingStateAsync(16, 4, 0, token),
            () => client.DeleteRecordingsAsync(16, token),
            () => client.GetFiguresAsync([16, 15], token),
            () => client.GetFiguresListAsync(30, 30, token),
            () => client.DeleteRecordingAsync(16, 4, token),
            () => client.GetTrainingIdsAsync(token),
            () => client.GetSeriesIdsAsync(new SeriesFilterDto { Origin = SeriesOrigins.LiveRun }, token),
            () => client.GetRecordingIdsAsync(16, token),
            () => client.GetFiguresIdsAsync(token),
            () => client.GetExperimentsAsync(20, 20, token),
            () => client.GetExperimentAsync(7, token),
            () => client.StartExperimentAsync(new StartExperimentDto(), "key", token),
            () => client.StopExperimentAsync(7, token),
            () => client.DeleteExperimentAsync(7, token),
        ];

        foreach (var call in calls)
        {
            await Assert.ThrowsExactlyAsync<ApiException>(call);
        }

        string[] expected =
        [
            "GET /api/options",
            "GET /api/presets",
            "POST /api/presets",
            "DELETE /api/presets/3",
            "POST /api/live-runs",
            "GET /api/live-runs/current",
            $"GET /api/live-runs/{LiveRun}",
            $"GET /api/live-runs/{LiveRun}/steps?from=101&take=50",
            $"GET /api/live-runs/{LiveRun}/steps?before=101&take=50&actor=7",
            $"GET /api/live-runs/{LiveRun}/state?step=9",
            $"POST /api/live-runs/{LiveRun}/stop",
            $"DELETE /api/live-runs/{LiveRun}",
            $"POST /api/live-runs/{LiveRun}/save",
            "GET /api/series?skip=20&take=10",
            "GET /api/series?skip=0&take=1&origin=LiveRun&unfinished=true",
            "GET /api/series/16",
            "POST /api/series",
            "POST /api/series/16/stop",
            "POST /api/series/stop",
            "POST /api/series/16/resume",
            "DELETE /api/series/16",
            "GET /api/series/16/recordings?skip=0&take=20",
            "GET /api/series/16/recordings/4/steps?from=1&take=100",
            "GET /api/series/16/recordings/4/steps?from=101&take=1&actor=7",
            "GET /api/series/16/recordings/4/state?step=0",
            "DELETE /api/series/16/recordings",
            "GET /api/statistics?seriesId=16&seriesId=15",
            "GET /api/statistics/series?skip=30&take=30",
            "DELETE /api/series/16/recordings/4",
            "GET /api/trainings/ids",
            "GET /api/series/ids?origin=LiveRun",
            "GET /api/series/16/recordings/ids",
            "GET /api/statistics/series/ids",
            "GET /api/experiments?skip=20&take=20",
            "GET /api/experiments/7",
            "POST /api/experiments",
            "POST /api/experiments/7/stop",
            "DELETE /api/experiments/7",
        ];
        CollectionAssert.AreEqual(expected, requests);
    }

    private static ApiClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> answer) =>
        new(new HttpClient(new FakeServer(answer)) { BaseAddress = new Uri("http://localhost/") });

    private static HttpResponseMessage Answer(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakeServer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer(request));
    }
}
