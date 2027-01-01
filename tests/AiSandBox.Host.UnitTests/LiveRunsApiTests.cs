using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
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
                VisionRadius = 5,
                Brain = "Random",
                ModelId = null,
                ModelName = null,
                ModelDeleted = false,
                Seed = long.MinValue,
                Enemies = new EnemiesDto
                {
                    Way = "FixedNumber", Value = null, Count = 0, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser",
                },
                Steps = ended.Steps,
                AllSteps = ended.Steps,
                Turns = ended.Turns,
                Outcome = "ExitReached",
                CaughtBy = null,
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
        Assert.AreEqual(
            (10, 10, 20, 200, 3, 5),
            (other.Width, other.Height, other.BlockSharePercent, other.MaxTurns, other.ActorSpeed, other.VisionRadius));
        await AssertFailedAsync(host, HttpMethod.Get, path, HttpStatusCode.NotFound, "LiveRunNotFound");
    }

    [TestMethod]
    [DataRow("GET", "")]
    [DataRow("GET", "/steps")]
    [DataRow("GET", "/state?step=0")]
    [DataRow("POST", "/stop")]
    [DataRow("POST", "/save")]
    [DataRow("DELETE", "")]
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
    [DataRow("DELETE", "/api/live-runs/abc", null, "id")]
    [DataRow("DELETE", "/api/live-runs/current", null, "id")]
    [DataRow("GET", "/api/live-runs/current/steps", null, "id")]
    [DataRow("GET", Unknown + "/steps?from=0", null, "from")]
    [DataRow("GET", Unknown + "/steps?from=abc", null, "from")]
    [DataRow("GET", Unknown + "/steps?take=0", null, "take")]
    [DataRow("GET", Unknown + "/steps?take=101", null, "take")]
    [DataRow("GET", Unknown + "/state", null, "step")]
    [DataRow("GET", Unknown + "/state?step=-1", null, "step")]
    [DataRow("GET", Unknown + "/state?step=2147483648", null, "step")]
    [DataRow("POST", "/api/live-runs", """{"width":1,"height":0,"blockSharePercent":51,"maxTurns":0,"actorSpeed":0,"visionRadius":-2}""",
        "actorSpeed", "blockSharePercent", "height", "maxTurns", "visionRadius", "width")]
    [DataRow("POST", "/api/live-runs", """{"width":151,"height":101,"blockSharePercent":-1,"maxTurns":10001,"actorSpeed":11,"visionRadius":101}""",
        "actorSpeed", "blockSharePercent", "height", "maxTurns", "visionRadius", "width")]
    [DataRow("POST", "/api/live-runs", """{"brain":"Clever"}""", "brain")]
    [DataRow("POST", "/api/live-runs", """{"brain":"chaser"}""", "brain")]
    [DataRow("POST", "/api/live-runs", """{"brain":"trainedModel"}""", "modelId")]
    [DataRow("POST", "/api/live-runs", """{"modelId":1}""", "modelId")]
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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelledOneIsGone(bool isRunning)
    {
        var brain = new Brain(token => isRunning
            ? new TaskCompletionSource<ActorAction>().Task.WaitAsync(token)
            : throw new InvalidOperationException());
        await using var host = new SeriesApi(brain.Register);
        using var response = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        var path = $"/api/live-runs/{(await ReadAsync<LiveRunStartedDto>(response)).Id}";
        if (!isRunning)
        {
            Assert.AreEqual("Failed", (await WaitForEndAsync(host, (await GetAsync<LiveRunDto>(host, path)).Id)).State);
        }

        using var cancel = await SendAsync(host, HttpMethod.Delete, path);

        Assert.AreEqual(HttpStatusCode.NoContent, cancel.StatusCode);
        using var current = await SendAsync(host, HttpMethod.Get, "/api/live-runs/current");
        Assert.AreEqual(HttpStatusCode.NoContent, current.StatusCode);
        await AssertFailedAsync(host, HttpMethod.Get, path, HttpStatusCode.NotFound, "LiveRunNotFound");
        await AssertFailedAsync(host, HttpMethod.Delete, path, HttpStatusCode.NotFound, "LiveRunNotFound");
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

    /// <summary>With the whole map visible the GoRight brain takes the shortest path, so the steps show that it has played.</summary>
    [TestMethod]
    public async Task ChosenBrainPlays()
    {
        await using var host = new SeriesApi();
        for (var seed = 1; seed <= 20; seed++)
        {
            using var response = await SendAsync(
                host,
                HttpMethod.Post,
                "/api/live-runs",
                $$"""{"width":20,"height":15,"blockSharePercent":30,"visionRadius":-1,"brain":"GoRight","seed":{{seed}}}""");
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;

            var ended = await WaitForEndAsync(host, id);

            var map = await GetAsync<MapDto>(host, $"/api/live-runs/{id}/state?step=0");
            var shortestPath = GridPaths.FindShortestPath(new WorldState(map.Width!.Value, map.Height!.Value,
            [
                .. map.Objects!.Select(item => new GridObjectState(
                    Enum.Parse<GridObjectKind>(item!.Kind!, ignoreCase: true),
                    item.Id!.Value,
                    new Position(item.X!.Value, item.Y!.Value))),
            ]));
            Assert.AreEqual(
                ("Completed", "GoRight", "ExitReached", shortestPath),
                (ended.State, ended.Brain, ended.Outcome, ended.Steps),
                $"Seed {seed}");
        }
    }

    /// <summary>The steps come in pieces of at most 100, each with the cells before it.</summary>
    [TestMethod]
    public async Task StepsOfALongLiveRunFitTogether()
    {
        await using var host = new SeriesApi();
        using var response = await SendAsync(
            host, HttpMethod.Post, "/api/live-runs", """{"width":14,"height":11,"blockSharePercent":15,"seed":5}""");
        var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;
        var path = $"/api/live-runs/{id}";
        var total = (await WaitForEndAsync(host, id)).Steps;
        Assert.IsGreaterThan(200, total);
        var steps = new List<ViewedStepDto>();
        while (steps.Count < total)
        {
            // Omitted, from is 1 and take is 100.
            var query = steps.Count == 0 ? "" : $"?from={steps.Count + 1}&take=100";
            var page = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"{path}/steps{query}");
            Assert.AreEqual((Math.Min(100, total - steps.Count), total), (page.Items.Count, page.Total));
            steps.AddRange(page.Items);
        }

        var one = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"{path}/steps?from=101&take=1");
        Assert.AreEqual((101, 1, total), (one.Items[0].Number, one.Items.Count, one.Total));
        foreach (var from in new[] { total + 1, int.MaxValue })
        {
            var behind = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"{path}/steps?from={from}");
            Assert.AreEqual((0, total), (behind.Items.Count, behind.Total));
        }

        var map = await GetAsync<MapDto>(host, $"{path}/state?step=0");
        var actor = map.Objects!.Single(item => item!.Kind == "actor")!;
        var cell = new PositionDto(actor.X!.Value, actor.Y!.Value);
        Assert.AreSequenceEqual(Enumerable.Range(1, total), steps.Select(step => step.Number));
        var (turn, stepsOfTurn) = (1, 0);
        foreach (var step in steps)
        {
            Assert.AreEqual((actor.Id, cell), (step.Actor, step.ActorPosition), $"Step {step.Number}");
            Assert.AreEqual(turn, step.Turn);

            // The turn ends with its third step or with a stay.
            (turn, stepsOfTurn) = step.Action == "stay" || stepsOfTurn == 2 ? (turn + 1, 0) : (turn, stepsOfTurn + 1);
            if (step.Result == "moved")
            {
                var change = step.Changes.Single();
                Assert.AreEqual((actor.Id, cell), (change.Id, change.From));
                Assert.AreEqual(1, Math.Max(Math.Abs(change.To.X - cell.X), Math.Abs(change.To.Y - cell.Y)));
                cell = change.To;
            }
            else
            {
                Assert.AreEqual(step.Action == "stay" ? "stayed" : "blocked", step.Result);
                Assert.IsEmpty(step.Changes);
            }

            if (step.Number % 60 == 0 || step.Number == total)
            {
                var after = await GetAsync<MapDto>(host, $"{path}/state?step={step.Number}");
                Assert.AreSequenceEqual(
                    map.Objects!.Select(item => item == actor ? item with { X = cell.X, Y = cell.Y } : item), after.Objects!);
            }
        }

        // Every kind of step was there.
        Assert.HasCount(3, steps.Select(step => step.Result).Distinct());
    }

    [TestMethod]
    public async Task EveryActionHasItsNameInTheSteps()
    {
        var actions = new Queue<ActorAction>(EveryMove.Steps.Select(step => step.Action));
        var brain = new Brain(_ => Task.FromResult(actions.Dequeue()));
        await using var host = new SeriesApi(brain.Register);

        // With this seed the actor and the exit are where the script needs them.
        using var response = await SendAsync(
            host,
            HttpMethod.Post,
            "/api/live-runs",
            $$"""{"width":{{EveryMove.Width}},"height":{{EveryMove.Height}},"blockSharePercent":0,"seed":2}""");
        var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;
        var ended = await WaitForEndAsync(host, id);
        var map = await GetAsync<MapDto>(host, $"/api/live-runs/{id}/state?step=0");
        Assert.AreSequenceEqual(
            ["actor 0 0", "exit 3 1"], map.Objects!.Select(item => $"{item!.Kind} {item.X} {item.Y}").Order());

        var steps = await GetAsync<PagedListDto<ViewedStepDto>>(host, $"/api/live-runs/{id}/steps");

        Assert.AreEqual(("Completed", "ExitReached", EveryMove.Steps.Length), (ended.State, ended.Outcome, steps.Total));
        var cell = new PositionDto(0, 0);
        foreach (var (expected, step) in EveryMove.Steps.Zip(steps.Items))
        {
            Assert.AreEqual((expected.Name, expected.Result, cell), (step.Action, step.Result, step.ActorPosition), $"{step.Number}");
            var next = new PositionDto(expected.X, expected.Y);
            Assert.AreSequenceEqual(
                expected.Result == "moved" ? [(cell, next)] : [], step.Changes.Select(change => (change.From, change.To)));
            cell = next;
        }
    }

    [TestMethod]
    public async Task BrainThatFailsAtTheSetUpLeavesNoMap()
    {
        const string secret = "a detail for the log";
        var brain = new Brain(_ => throw new InvalidOperationException()) { SetUpFailure = new InvalidOperationException(secret) };
        await using var host = new SeriesApi(brain.Register);
        using var response = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;

        var ended = await WaitForEndAsync(host, id);

        Assert.AreEqual(("Failed", 0, null), (ended.State, ended.Steps, ended.Outcome));
        var error = host.Log.Events.Single(entry => entry.Level == LogEventLevel.Error);
        Assert.AreEqual(secret, error.Exception?.Message);
        Assert.AreEqual(new LiveRunFailureDto("Unexpected", 1, error.TraceId?.ToHexString()), ended.Failure);
        Assert.DoesNotContain(secret, await host.GetAsync($"/api/live-runs/{id}", TestContext.CancellationToken));
        await AssertFailedAsync(
            host, HttpMethod.Get, $"/api/live-runs/{id}/state?step=0", HttpStatusCode.NotFound, "StepNotPlayed");
        Assert.AreEqual(0, (await GetAsync<PagedListDto<ViewedStepDto>>(host, $"/api/live-runs/{id}/steps")).Total);
    }

    [TestMethod]
    public async Task LiveRunIsStoppedWhileItsMapIsMade()
    {
        var runner = new HeldRunner();
        await using var host = new SeriesApi(runner.Register);
        using var response = await SendAsync(host, HttpMethod.Post, "/api/live-runs");
        var path = $"/api/live-runs/{(await ReadAsync<LiveRunStartedDto>(response)).Id}";
        await runner.Reached.WaitAsync(WaitLimit, TestContext.CancellationToken);

        Assert.AreEqual("Running", (await GetAsync<LiveRunDto>(host, path)).State);
        await AssertFailedAsync(host, HttpMethod.Get, $"{path}/state?step=0", HttpStatusCode.NotFound, "StepNotPlayed");
        using var stopped = await SendAsync(host, HttpMethod.Post, $"{path}/stop");

        Assert.AreEqual(HttpStatusCode.NoContent, stopped.StatusCode);
        var ended = await GetAsync<LiveRunDto>(host, path);
        Assert.AreEqual(("Stopped", 0, 0, null, null), (ended.State, ended.Steps, ended.Turns, ended.Outcome, ended.Failure));
        await AssertFailedAsync(host, HttpMethod.Post, $"{path}/stop", HttpStatusCode.Conflict, "LiveRunStateConflict");
        await AssertFailedAsync(host, HttpMethod.Post, $"{path}/save", HttpStatusCode.Conflict, "LiveRunStateConflict");
    }

    [TestMethod]
    public async Task RestartOfHostEndsTheLiveRunAndItsIdIsNotUsedAgain()
    {
        var ids = new HashSet<Guid>();
        for (var start = 0; start < 3; start++)
        {
            var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var brain = new Brain(token =>
            {
                asked.TrySetResult();
                return new TaskCompletionSource<ActorAction>().Task.WaitAsync(token);
            });
            await using var host = new SeriesApi(brain.Register);
            Assert.AreEqual(
                HttpStatusCode.NoContent, (await SendAsync(host, HttpMethod.Get, "/api/live-runs/current")).StatusCode);
            foreach (var old in ids)
            {
                await AssertFailedAsync(
                    host, HttpMethod.Get, $"/api/live-runs/{old}", HttpStatusCode.NotFound, "LiveRunNotFound");
            }

            using var response = await SendAsync(host, HttpMethod.Post, "/api/live-runs", """{"seed":1}""");
            var id = (await ReadAsync<LiveRunStartedDto>(response)).Id;
            Assert.IsTrue(ids.Add(id));
            await asked.Task.WaitAsync(WaitLimit, TestContext.CancellationToken);

            // A shutdown in the middle of the episode.
            await host.DisposeAsync();

            var message = $"Live run {id} stopped after 0 steps";
            Assert.HasCount(1, host.Log.Events.Where(entry =>
                entry.RenderMessage(CultureInfo.InvariantCulture).Replace("\"", "", StringComparison.Ordinal) == message));
            Assert.DoesNotContain(entry => entry.Level >= LogEventLevel.Error, host.Log.Events);
        }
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
        /// <summary>Thrown before the first decision.</summary>
        public Exception? SetUpFailure { get; init; }

        public void Register(IServiceCollection services) => services.AddSingleton<IDecisionService>(this);

        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => SetUpFailure is null ? this : throw SetUpFailure;

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken) =>
            [new ActorDecision(observations.Single().ActorId, await decide(cancellationToken))];
    }

    /// <summary>The real runner, but the map takes until the episode is stopped.</summary>
    private sealed class HeldRunner
    {
        private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Reached => reached.Task;

        public void Register(IServiceCollection services)
        {
            var real = services.Last(service => service.ServiceType == typeof(IEpisodeRunner)).ImplementationType!;
            services.AddSingleton<IEpisodeRunner>(provider =>
                new Runner(this, (IEpisodeRunner)ActivatorUtilities.CreateInstance(provider, real)));
        }

        private sealed class Runner(HeldRunner hold, IEpisodeRunner real) : IEpisodeRunner
        {
            public async Task<EpisodeResult> RunAsync(
                EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken)
            {
                hold.reached.SetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                return await real.RunAsync(setup, listener, cancellationToken);
            }
        }
    }
}
