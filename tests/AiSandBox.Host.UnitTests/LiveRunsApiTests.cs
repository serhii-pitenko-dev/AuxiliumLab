using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests of live runs with the real Simulation, without a database.</summary>
[TestClass]
public sealed class LiveRunsApiTests
{
    private const string Unknown = "/api/live-runs/0f8fad5b-d9cb-469f-a165-70867728950e";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task LiveRunIsStartedReadAndReplaced()
    {
        await using var host = new SeriesApi();
        using (var none = await SendAsync(host, HttpMethod.Get, "/api/live-runs/current"))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, none.StatusCode);
            Assert.AreEqual("", await none.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        // The map and the brain are those of an old seed, see EpisodeTests; only what the API adds is checked here.
        using var response = await SendAsync(
            host,
            HttpMethod.Post,
            "/api/live-runs",
            """{"width":5,"height":4,"blockSharePercent":40,"maxTurns":10000,"actorSpeed":3,"brain":"random","seed":-9223372036854775808}""");
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        var started = await ReadAsync<LiveRunStartedDto>(response);
        Assert.AreEqual(long.MinValue, started.Seed);
        Assert.AreEqual($"/api/live-runs/{started.Id}", response.Headers.Location?.AbsolutePath);

        var ended = await WaitForEndAsync(host, started.Id);
        Assert.AreEqual(
            new LiveRunDto
            {
                Id = started.Id,
                State = "Completed",
                Width = 5,
                Height = 4,
                BlockSharePercent = 40,
                MaxTurns = 10_000,
                ActorSpeed = 3,
                Brain = "Random",
                Seed = long.MinValue,
                Steps = ended.Steps,
                Turns = ended.Turns,
                Outcome = "ExitReached",
                Failure = null,
            },
            ended);
        Assert.AreEqual(ended, await GetAsync<LiveRunDto>(host, "/api/live-runs/current"));

        var path = $"/api/live-runs/{started.Id}";
        var last = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"{path}/steps?from={ended.Steps}&take=100");
        Assert.AreEqual((1, ended.Steps), (last.Items.Count, last.Total));
        Assert.AreEqual((ended.Steps, ended.Turns), (last.Items[0].Number, last.Items[0].Turn));
        var map = await GetAsync<MapDto>(host, $"{path}/state?step={ended.Steps}");
        var exit = map.Objects!.Single(item => item!.Kind == "exit")!;
        Assert.AreEqual(new PositionDto(exit.X!.Value, exit.Y!.Value), last.Items[0].Changes.Single().To);
        Assert.AreEqual((5, 4), (map.Width, map.Height));
        await AssertFailedAsync(
            host, HttpMethod.Get, $"{path}/state?step={ended.Steps + 1}", HttpStatusCode.NotFound, "StepNotPlayed");
        await AssertFailedAsync(host, HttpMethod.Post, $"{path}/stop", HttpStatusCode.Conflict, "LiveRunStateConflict");
        host.Commands.Failure = new DatabaseNotReadyException();
        await AssertFailedAsync(host, HttpMethod.Post, $"{path}/save", HttpStatusCode.ServiceUnavailable, "DatabaseNotReady");

        // Without a body: all defaults and a random seed.
        using var second = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        Assert.AreEqual(HttpStatusCode.Created, second.StatusCode);
        var other = await WaitForEndAsync(host, (await ReadAsync<LiveRunStartedDto>(second)).Id);
        Assert.AreEqual((10, 10, 20, 200, 3), (other.Width, other.Height, other.BlockSharePercent, other.MaxTurns, other.ActorSpeed));
        await AssertFailedAsync(host, HttpMethod.Get, path, HttpStatusCode.NotFound, "LiveRunNotFound");
    }

    [TestMethod]
    [DataRow("GET", "")]
    [DataRow("GET", "/steps")]
    [DataRow("GET", "/state?step=0")]
    [DataRow("POST", "/stop")]
    [DataRow("POST", "/save")]
    public async Task UnknownLiveRunIsNotFound(string method, string path)
    {
        await using var host = new SeriesApi();

        await AssertFailedAsync(host, new HttpMethod(method), $"{Unknown}{path}", HttpStatusCode.NotFound, "LiveRunNotFound");
    }

    [TestMethod]
    [DataRow("GET", "/api/live-runs/abc", null, "id")]
    [DataRow("GET", "/api/live-runs/1", null, "id")]
    [DataRow("POST", "/api/live-runs/abc/stop", null, "id")]
    [DataRow("POST", "/api/live-runs/abc/save", null, "id")]
    [DataRow("GET", "/api/live-runs/current/steps", null, "id")]
    [DataRow("GET", Unknown + "/steps?from=0", null, "from")]
    [DataRow("GET", Unknown + "/steps?from=abc", null, "from")]
    [DataRow("GET", Unknown + "/steps?take=0", null, "take")]
    [DataRow("GET", Unknown + "/steps?take=101", null, "take")]
    [DataRow("GET", Unknown + "/state", null, "step")]
    [DataRow("GET", Unknown + "/state?step=-1", null, "step")]
    [DataRow("GET", Unknown + "/state?step=2147483648", null, "step")]
    [DataRow("POST", "/api/live-runs", """{"width":1,"height":0,"blockSharePercent":51,"maxTurns":0,"actorSpeed":0}""",
        "actorSpeed", "blockSharePercent", "height", "maxTurns", "width")]
    [DataRow("POST", "/api/live-runs", """{"width":101,"height":101,"blockSharePercent":-1,"maxTurns":10001,"actorSpeed":11}""",
        "actorSpeed", "blockSharePercent", "height", "maxTurns", "width")]
    [DataRow("POST", "/api/live-runs", """{"brain":"Clever"}""", "brain")]
    [DataRow("POST", "/api/live-runs", """{"seed":9223372036854775808}""", "seed")]
    [DataRow("POST", "/api/live-runs", "nonsense", "")]
    public async Task RequestThatIsNotValidIsRejected(string method, string path, string? body, params string[] fields)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            new HttpMethod(method), path, body is null ? null : Json(body), fields, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, (await SendAsync(host, HttpMethod.Get, "/api/live-runs/current")).StatusCode);
    }

    [TestMethod]
    public async Task RunningOneRefusesAnotherAndIsStopped()
    {
        // It never decides, and the shutdown at the end of the test must not wait for it.
        var brain = new Brain(token => new TaskCompletionSource<ActorAction>().Task.WaitAsync(token));
        await using var host = new SeriesApi(brain.Register);
        using var response = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;

        await AssertFailedAsync(host, HttpMethod.Post, "/api/live-runs", HttpStatusCode.Conflict, "LiveRunStateConflict");
        await AssertFailedAsync(
            host, HttpMethod.Post, $"/api/live-runs/{id}/save", HttpStatusCode.Conflict, "LiveRunStateConflict");
        using var stop = await SendAsync(host, HttpMethod.Post, $"/api/live-runs/{id}/stop");
        Assert.AreEqual(HttpStatusCode.NoContent, stop.StatusCode);
        Assert.AreEqual("Stopped", (await GetAsync<LiveRunDto>(host, "/api/live-runs/current")).State);

        using var second = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        Assert.AreEqual(HttpStatusCode.Created, second.StatusCode);
    }

    /// <summary>The TraceId of the answer finds the exception in the log, although the request has ended long before.</summary>
    [TestMethod]
    public async Task FailureHasTheTraceIdOfTheLogAndNoText()
    {
        const string secret = "a detail for the log";
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var brain = new Brain(async token =>
        {
            await answered.Task.WaitAsync(token);
            throw new InvalidOperationException(secret);
        });
        await using var host = new SeriesApi(brain.Register);
        const string traceId = "0af7651916cd43dd8448eb211c80319c";
        using var response = await host.SendAsync(
            HttpMethod.Post,
            "/api/live-runs",
            null,
            TestContext.CancellationToken,
            ("traceparent", $"00-{traceId}-b7ad6b7169203331-01"));
        var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;
        answered.SetResult();

        await WaitForEndAsync(host, id);
        var text = await host.GetAsync($"/api/live-runs/{id}", TestContext.CancellationToken);

        Assert.DoesNotContain(secret, text);
        using var json = JsonDocument.Parse(text);
        Assert.AreEqual("Failed", json.RootElement.GetProperty("state").GetString());
        Assert.AreEqual(
            $$"""{"code":"Unexpected","step":1,"traceId":"{{traceId}}"}""",
            json.RootElement.GetProperty("failure").GetRawText());
        var error = host.Log.Events.Single(entry => entry.Level == LogEventLevel.Error);
        Assert.AreEqual(secret, error.Exception?.Message);
        Assert.AreEqual(traceId, error.TraceId?.ToHexString());
        Assert.AreEqual(id.ToString(), error.Properties["LiveRunId"].ToString());
    }

    [TestMethod]
    [DataRow(true, HttpStatusCode.Created)]
    [DataRow(false, HttpStatusCode.OK)]
    public async Task SaveAnswersWithTheSeries(bool creates, HttpStatusCode status)
    {
        await using var host = new SeriesApi();
        host.Commands.Creates = creates;
        using var start = await SendAsync(host, HttpMethod.Post, "/api/live-runs", """{"seed":1}""");
        var id = (await ReadAsync<LiveRunStartedDto>(start)).Id;
        await WaitForEndAsync(host, id);

        using var response = await SendAsync(host, HttpMethod.Post, $"/api/live-runs/{id}/save");

        Assert.AreEqual(status, response.StatusCode);
        Assert.AreEqual(new SeriesStartedDto(7, 1), await ReadAsync<SeriesStartedDto>(response));
        Assert.AreEqual(creates ? "/api/series/7" : null, response.Headers.Location?.AbsolutePath);
        Assert.AreEqual($"live:{id}", host.Commands.Started?.RequestKey);
    }

    private Task<HttpResponseMessage> SendAsync(SeriesApi host, HttpMethod method, string path, string? body = null) =>
        host.SendAsync(method, path, body is null ? null : Json(body), TestContext.CancellationToken);

    private Task AssertFailedAsync(SeriesApi host, HttpMethod method, string path, HttpStatusCode status, string code) =>
        host.AssertFailedAsync(method, path, null, status, code, TestContext.CancellationToken);

    private async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(TestContext.CancellationToken))!;

    private async Task<T> GetAsync<T>(SeriesApi host, string path)
    {
        using var response = await SendAsync(host, HttpMethod.Get, path);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<T>(response);
    }

    private async Task<LiveRunDto> WaitForEndAsync(SeriesApi host, Guid id)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        limit.CancelAfter(WaitLimit);
        while (true)
        {
            var liveRun = await GetAsync<LiveRunDto>(host, $"/api/live-runs/{id}");
            if (liveRun.State != "Running")
            {
                return liveRun;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(5), limit.Token);
        }
    }

    /// <summary>Decides as the test wants.</summary>
    private sealed class Brain(Func<CancellationToken, Task<ActorAction>> decide) : IDecisionService, IEpisodeDecisions
    {
        public void Register(IServiceCollection services) => services.AddSingleton<IDecisionService>(this);

        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken) =>
            [new ActorDecision(observations.Single().ActorId, await decide(cancellationToken))];
    }
}
