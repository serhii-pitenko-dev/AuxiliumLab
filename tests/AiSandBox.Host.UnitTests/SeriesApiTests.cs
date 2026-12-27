using System.Net;
using System.Text.Json;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests of the series API, without a database.</summary>
[TestClass]
public sealed class SeriesApiTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task BodyThatIsTooLargeForTheServerIsAnErrorOfTheClient()
    {
        await using var host = new SeriesApi(maxBodySize: 100);

        await AssertRefusedAsync(host, Json($$"""{"episodes":1{{new string(' ', 100)}}}"""), HttpStatusCode.RequestEntityTooLarge);

        Assert.IsNull(host.Commands.Started);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest)]
    [DataRow(HttpStatusCode.RequestTimeout)]
    public async Task RequestThatTheServerRefusesKeepsItsStatus(HttpStatusCode status)
    {
        await using var host = new SeriesApi();
        host.Commands.Failure = new BadHttpRequestException("secret", (int)status);

        await AssertRefusedAsync(host, Json("""{"episodes":1}"""), status);
    }

    [TestMethod]
    // Limits.
    [DataRow("""{"episodes":0}""", "episodes")]
    [DataRow("""{"episodes":1000001}""", "episodes")]
    [DataRow("""{"episodes":1,"width":1}""", "width")]
    [DataRow("""{"episodes":1,"width":151}""", "width")]
    [DataRow("""{"episodes":1,"height":0}""", "height")]
    [DataRow("""{"episodes":1,"height":101}""", "height")]
    [DataRow("""{"episodes":1,"blockSharePercent":-1}""", "blockSharePercent")]
    [DataRow("""{"episodes":1,"blockSharePercent":51}""", "blockSharePercent")]
    [DataRow("""{"episodes":1,"maxTurns":0}""", "maxTurns")]
    [DataRow("""{"episodes":1,"maxTurns":10001}""", "maxTurns")]
    [DataRow("""{"episodes":1,"actorSpeed":0}""", "actorSpeed")]
    [DataRow("""{"episodes":1,"actorSpeed":11}""", "actorSpeed")]
    [DataRow("""{"episodes":1,"visionRadius":-2}""", "visionRadius")]
    [DataRow("""{"episodes":1,"visionRadius":101}""", "visionRadius")]
    [DataRow("""{"episodes":1,"threads":0}""", "threads")]
    [DataRow("""{"episodes":1,"threads":5}""", "threads")]
    [DataRow("""{"episodes":1,"brain":"Clever"}""", "brain")]
    [DataRow("""{"episodes":1,"brain":"Chaser"}""", "brain")]
    [DataRow("""{"episodes":1,"brain":"1"}""", "brain")]
    [DataRow("""{"episodes":1,"brain":""}""", "brain")]
    [DataRow("""{"episodes":1,"brain":"TrainedModel"}""", "modelId")]
    [DataRow("""{"episodes":1,"brain":"GoRight","modelId":1}""", "modelId")]
    [DataRow("""{"episodes":1,"brain":"TrainedModel","modelId":"x"}""", "modelId")]
    [DataRow("""{"width":0,"height":0}""", "episodes", "height", "width")]
    // Missing.
    [DataRow("{}", "episodes")]
    [DataRow("null", "episodes")]
    [DataRow("", "episodes")]
    // Cannot be read.
    [DataRow("""{"episodes":2147483648}""", "episodes")]
    [DataRow("""{"episodes":1.5}""", "episodes")]
    [DataRow("""{"episodes":1,"seed":9223372036854775808}""", "seed")]
    [DataRow("""{"episodes":1,"width":"wide"}""", "width")]
    [DataRow("""{"episodes":1,"Width":"wide"}""", "width")]
    [DataRow("""{"episodes":1,"brain":1}""", "brain")]
    [DataRow("nonsense", "")]
    [DataRow("[]", "")]
    public async Task StartRejectsABodyThatIsNotValid(string body, params string[] fields)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            HttpMethod.Post, "/api/series", Json(body), fields, TestContext.CancellationToken);

        Assert.IsNull(host.Commands.Started);
    }

    [TestMethod]
    [DataRow("GET", "/api/series/abc", "id")]
    [DataRow("GET", "/api/series/9223372036854775808", "id")]
    [DataRow("DELETE", "/api/series/1.5", "id")]
    [DataRow("POST", "/api/series/abc/stop", "id")]
    [DataRow("POST", "/api/series/abc/resume", "id")]
    [DataRow("GET", "/api/series?skip=abc", "skip")]
    [DataRow("GET", "/api/series?skip=2147483648", "skip")]
    [DataRow("GET", "/api/series?skip=-1", "skip")]
    [DataRow("GET", "/api/series?take=0", "take")]
    [DataRow("GET", "/api/series?take=101", "take")]
    [DataRow("GET", "/api/series?skip=x&take=y", "skip", "take")]
    public async Task IdOrPageThatIsNotValidIsRejected(string method, string path, params string[] fields)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            new HttpMethod(method), path, null, fields, TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("""{"threads":5}""", "threads")]
    [DataRow("""{"threads":"many"}""", "threads")]
    [DataRow("nonsense", "")]
    public async Task ResumeRejectsABodyThatIsNotValid(string body, string field)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            HttpMethod.Post, "/api/series/7/resume", Json(body), [field], TestContext.CancellationToken);

        Assert.IsNull(host.Commands.Resumed);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", null)]
    [DataRow("{}", null)]
    [DataRow("""{"threads":4}""", 4)]
    public async Task ResumeWorksWithAndWithoutABody(string? body, int? threads)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/series/7/resume", body is null ? null : Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.AreEqual((7L, threads), host.Commands.Resumed);
    }

    [TestMethod]
    [DataRow(long.MinValue)]
    [DataRow(long.MaxValue)]
    [DataRow(0L)]
    public async Task StartReturnsIdSeedAndLocation(long seed)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/series", Json($$"""{"episodes":1,"seed":{{seed}}}"""), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual("/api/series/7", response.Headers.Location?.AbsolutePath);
        Assert.AreEqual(
            $$"""{"id":7,"seed":{{seed}}}""",
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.AreEqual(
            new StartSeriesCommand(new SeriesSettings { Episodes = 1, EnemyAmount = EnemyAmount.Fixed(0) }, seed, null),
            host.Commands.Started);
    }

    [TestMethod]
    [DataRow("a")]
    [DataRow("0f8fad5b-D9CB-469f-a165-70867728950e")]
    [DataRow("1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890", DisplayName = "100 characters")]
    public async Task RepeatedStartReturnsTheSeriesOfItsKey(string key)
    {
        await using var host = new SeriesApi();
        foreach (var creates in new[] { true, false })
        {
            host.Commands.Creates = creates;

            using var response = await host.SendAsync(
                HttpMethod.Post,
                "/api/series",
                Json("""{"episodes":1,"seed":5}"""),
                TestContext.CancellationToken,
                ("Idempotency-Key", key));

            Assert.AreEqual(creates ? HttpStatusCode.Created : HttpStatusCode.OK, response.StatusCode);
            Assert.AreEqual(
                $$"""{"id":7,"seed":{{(creates ? 5 : 1)}}}""",
                await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
            Assert.AreEqual(key, host.Commands.Started?.RequestKey);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("live:1")]
    [DataRow("a b")]
    [DataRow("a_b")]
    [DataRow("a,b")]
    [DataRow("a", "a")]
    [DataRow("12345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901", DisplayName = "101 characters")]
    public async Task KeyThatIsNotValidIsRejected(params string[] keys)
    {
        // On Kestrel: the in-memory server drops a header without a value.
        await using var host = new SeriesApi(maxBodySize: 1000);

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/series",
            Json("""{"episodes":1}"""),
            "ValidationFailed",
            ["idempotencyKey"],
            TestContext.CancellationToken,
            [.. keys.Select(key => ("Idempotency-Key", key))]);

        Assert.IsNull(host.Commands.Started);
    }

    [TestMethod]
    public async Task StartWithoutASeedReturnsTheRandomOne()
    {
        await using var host = new SeriesApi();
        var seeds = new HashSet<long>();
        for (var i = 0; i < 2; i++)
        {
            using var response = await host.SendAsync(
                HttpMethod.Post, "/api/series", Json("""{"episodes":1}"""), TestContext.CancellationToken);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));

            var seed = body.RootElement.GetProperty("seed").GetInt64();
            Assert.AreEqual(host.Commands.Started?.Seed, seed);
            seeds.Add(seed);
        }

        Assert.HasCount(2, seeds);
    }

    [TestMethod]
    public async Task StartPassesEverySettingOn()
    {
        await using var host = new SeriesApi();
        const string body = """
            {"episodes":1000000,"width":100,"height":1,"blockSharePercent":50,"maxTurns":10000,"actorSpeed":10,"visionRadius":100,
             "brain":"random","seed":5,"threads":4}
            """;

        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/series", Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var settings = new SeriesSettings
        {
            Episodes = 1_000_000,
            Map = new MapSettings { Width = 100, Height = 1, BlockSharePercent = 50 },
            EnemyAmount = EnemyAmount.Fixed(0),
            MaxTurns = 10_000,
            ActorSpeed = 10,
            VisionRadius = 100,
            ActorBrain = BrainKind.Random,
        };
        Assert.AreEqual(new StartSeriesCommand(settings, 5, 4), host.Commands.Started);
    }

    [TestMethod]
    [DataRow("GET", "/api/series")]
    [DataRow("GET", "/api/series/1")]
    [DataRow("POST", "/api/series/stop")]
    [DataRow("POST", "/api/series/1/stop")]
    [DataRow("DELETE", "/api/series/1")]
    public async Task WithoutADatabaseTheAnswerIsNotReady(string method, string path)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            new HttpMethod(method), path, null, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.AreEqual("DatabaseNotReady", problem.RootElement.GetProperty("code").GetString());
    }

    [TestMethod]
    public async Task HostOfATestHasNoDatabaseOfTheDeveloper()
    {
        await using var factory = new HostFactory();
        await using var derived = factory.WithWebHostBuilder(_ => { });

        // Empty, not missing: it hides the value of the user secrets and of the environment.
        Assert.AreEqual("", derived.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:AiSandBox"]);
    }

    [TestMethod]
    public async Task HostServesRequestsWhenTheWorkerOfTheSeriesFails()
    {
        await using var factory = new HostFactory();
        var worker = new FailingWorker();
        await using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IQueueWorker>(worker)));
        using var client = failing.CreateClient();
        await worker.Called.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class FailingWorker : IQueueWorker
    {
        public TaskCompletionSource Called { get; } = new();

        public Task RunAsync(CancellationToken stoppingToken)
        {
            Called.SetResult();
            throw new InvalidOperationException("planned failure of the worker");
        }
    }

    /// <summary>The answer has nothing about the failure; the log has it once, as a warning.</summary>
    private async Task AssertRefusedAsync(SeriesApi host, HttpContent content, HttpStatusCode status)
    {
        await host.AssertFailedAsync(
            HttpMethod.Post, "/api/series", content, status, "ValidationFailed", TestContext.CancellationToken);
        var logged = host.Log.Events.Where(entry => entry.Exception is BadHttpRequestException).ToArray();
        Assert.HasCount(1, logged);
        Assert.AreEqual(LogEventLevel.Warning, logged[0].Level);
        Assert.IsFalse(host.Log.Events.Any(entry => entry.Level >= LogEventLevel.Error));
    }
}
