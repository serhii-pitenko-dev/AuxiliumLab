using System.Net;
using System.Text;
using System.Text.Json;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests of the series API, without a database.</summary>
[TestClass]
public sealed class SeriesApiTests
{
    private const int Processors = 4;

    public required TestContext TestContext { get; init; }

    [TestMethod]
    // Limits.
    [DataRow("""{"episodes":0}""", "episodes")]
    [DataRow("""{"episodes":1000001}""", "episodes")]
    [DataRow("""{"episodes":1,"width":1}""", "width")]
    [DataRow("""{"episodes":1,"width":101}""", "width")]
    [DataRow("""{"episodes":1,"height":0}""", "height")]
    [DataRow("""{"episodes":1,"height":101}""", "height")]
    [DataRow("""{"episodes":1,"blockSharePercent":-1}""", "blockSharePercent")]
    [DataRow("""{"episodes":1,"blockSharePercent":51}""", "blockSharePercent")]
    [DataRow("""{"episodes":1,"maxTurns":0}""", "maxTurns")]
    [DataRow("""{"episodes":1,"maxTurns":10001}""", "maxTurns")]
    [DataRow("""{"episodes":1,"actorSpeed":0}""", "actorSpeed")]
    [DataRow("""{"episodes":1,"actorSpeed":11}""", "actorSpeed")]
    [DataRow("""{"episodes":1,"threads":0}""", "threads")]
    [DataRow("""{"episodes":1,"threads":5}""", "threads")]
    [DataRow("""{"episodes":1,"brain":"Clever"}""", "brain")]
    [DataRow("""{"episodes":1,"brain":"1"}""", "brain")]
    [DataRow("""{"episodes":1,"brain":""}""", "brain")]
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

        await AssertInvalidAsync(host, HttpMethod.Post, "/api/series", Json(body), fields);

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

        await AssertInvalidAsync(host, new HttpMethod(method), path, null, fields);
    }

    [TestMethod]
    [DataRow("""{"threads":5}""", "threads")]
    [DataRow("""{"threads":"many"}""", "threads")]
    [DataRow("nonsense", "")]
    public async Task ResumeRejectsABodyThatIsNotValid(string body, string field)
    {
        await using var host = new SeriesApi();

        await AssertInvalidAsync(host, HttpMethod.Post, "/api/series/7/resume", Json(body), [field]);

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
        Assert.AreEqual(new StartSeriesCommand(new SeriesSettings { Episodes = 1 }, seed, null), host.Commands.Started);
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
            {"episodes":1000000,"width":100,"height":1,"blockSharePercent":50,"maxTurns":10000,"actorSpeed":10,
             "brain":"random","seed":5,"threads":4}
            """;

        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/series", Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var settings = new SeriesSettings
        {
            Episodes = 1_000_000,
            Map = new MapSettings { Width = 100, Height = 1, BlockSharePercent = 50 },
            MaxTurns = 10_000,
            ActorSpeed = 10,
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
            services.AddSingleton<ISeriesWorker>(worker)));
        using var client = failing.CreateClient();
        await worker.Called.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private async Task AssertInvalidAsync(
        SeriesApi host, HttpMethod method, string path, HttpContent? content, string[] fields)
    {
        using var response = await host.SendAsync(method, path, content, TestContext.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, body);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        Assert.AreEqual("ValidationFailed", problem.RootElement.GetProperty("code").GetString());
        var errors = problem.RootElement.GetProperty("errors").EnumerateObject().ToArray();
        CollectionAssert.AreEqual(
            fields, errors.Select(field => field.Name).Order(StringComparer.Ordinal).ToArray(), body);
        Assert.IsTrue(
            errors.All(field => field.Value.EnumerateArray().All(message => message.GetString() is not (null or ""))), body);
        // No type names of the JSON reader.
        Assert.DoesNotContain("System.", body);
    }

    /// <summary>Host with commands that only remember what they get. Reading, stop and cancel are the real ones.</summary>
    private sealed class SeriesApi : IAsyncDisposable
    {
        private readonly HostFactory factory = new();
        private readonly WebApplicationFactory<Program> configured;
        private readonly HttpClient client;

        public SeriesApi()
        {
            configured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services
                .AddSingleton(new ProcessorCount(Processors))
                .AddSingleton<IStartSeries>(Commands)
                .AddSingleton<IResumeSeries>(Commands)));
            client = configured.CreateClient();
        }

        public FakeCommands Commands { get; } = new();

        public async Task<HttpResponseMessage> SendAsync(
            HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            return await client.SendAsync(request, cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await configured.DisposeAsync();
            await factory.DisposeAsync();
        }
    }

    private sealed class FakeCommands : IStartSeries, IResumeSeries
    {
        public StartSeriesCommand? Started { get; private set; }

        public (long Id, int? Threads)? Resumed { get; private set; }

        public Task<long> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken)
        {
            Started = command;
            return Task.FromResult(7L);
        }

        public Task ExecuteAsync(long id, int? threads, CancellationToken cancellationToken)
        {
            Resumed = (id, threads);
            return Task.CompletedTask;
        }
    }

    private sealed class FailingWorker : ISeriesWorker
    {
        public TaskCompletionSource Called { get; } = new();

        public Task RunAsync(CancellationToken stoppingToken)
        {
            Called.SetResult();
            throw new InvalidOperationException("planned failure of the worker");
        }
    }
}
