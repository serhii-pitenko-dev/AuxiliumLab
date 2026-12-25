using System.Net;
using System.Net.Http.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>Series over a restart of Host, a stop of the database and a start without a usable database.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesRestartTests
{
    private static readonly (HttpMethod Method, string Path)[] Requests =
    [
        (HttpMethod.Get, ""), (HttpMethod.Get, "/1"), (HttpMethod.Post, ""), (HttpMethod.Post, "/1/stop"),
        (HttpMethod.Post, "/stop"), (HttpMethod.Post, "/1/resume"), (HttpMethod.Delete, "/1"),
    ];

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken, canBeStopped: true);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    /// <summary>Also: every episode that ended before the shutdown has its result.</summary>
    [TestMethod]
    public async Task ShutdownKeepsFinishedEpisodesAndTheNextStartInterrupts()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        const long seed = 5;
        scenario.Brain.Holds = key => key.SeriesSeed != seed || key.Number > 30;
        var first = await scenario.StartSeriesAsync(40, seed, threads: 4);
        var second = await scenario.StartSeriesAsync(1);
        await WaitForStartedEpisodesAsync(scenario, 34);

        await scenario.StopHostAsync();

        Assert.AreSequenceEqual(Enumerable.Range(1, 30), await scenario.GetSavedNumbersAsync(first.Id));
        await scenario.RestartAsync();
        var third = await scenario.StartSeriesAsync(1);
        Assert.AreEqual("Interrupted", (await scenario.GetAsync(first.Id)).State);
        Assert.AreEqual("Queued", (await scenario.GetAsync(second.Id)).State);
        Assert.AreEqual("Queued", (await scenario.GetAsync(third.Id)).State);
        Assert.HasCount(34, scenario.Brain.Started);

        using var body = JsonContent.Create(new { threads = 2 });
        Assert.AreEqual(
            (HttpStatusCode.NoContent, null),
            await scenario.SendForCodeAsync(HttpMethod.Post, $"/{first.Id}/resume", body));
        await WaitForStartedEpisodesAsync(scenario, 36);
        Assert.AreEqual(2, (await scenario.WaitForStateAsync(first.Id, "Running")).Threads);
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(third.Id, "Completed");

        Assert.AreEqual("Completed", (await scenario.GetAsync(first.Id)).State);
        Assert.AreEqual("Completed", (await scenario.GetAsync(second.Id)).State);
        Assert.AreSequenceEqual(Enumerable.Range(1, 40), await scenario.GetSavedNumbersAsync(first.Id));
        Assert.AreSequenceEqual(
            Enumerable.Range(31, 10), scenario.Brain.Started.Skip(34).Take(10).Select(key => key.Number).Order());
        Assert.AreSequenceEqual([second.Seed, third.Seed], scenario.Brain.Started.Skip(44).Select(key => key.SeriesSeed));
    }

    [TestMethod]
    [DataRow("stop")]
    [DataRow("cancel")]
    public async Task QueueGoesOnWhenTheInterruptedSeriesIsStoppedOrCancelled(string command)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var first = await scenario.BringToAsync("Interrupted");
        var second = await scenario.StartSeriesAsync(1);

        Assert.AreEqual(
            HttpStatusCode.NoContent,
            await (command == "stop"
                ? scenario.SendAsync(HttpMethod.Post, $"/{first.Id}/stop")
                : scenario.SendAsync(HttpMethod.Delete, $"/{first.Id}")));

        await scenario.WaitForStateAsync(second.Id, "Completed");
    }

    [TestMethod]
    public async Task HostWithoutAReachableDatabaseWorksWhenItIsBack()
    {
        var database = await server.CreateMigratedDatabaseAsync(TestContext.CancellationToken);
        await server.StopAsync(TestContext.CancellationToken);
        SeriesScenario? scenario = null;
        try
        {
            scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken);
            await AssertNotReadyAsync(scenario);
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }

        await using (scenario)
        {
            await AssertNewSeriesRunsAsync(scenario);
        }
    }

    [TestMethod]
    public async Task HostWithoutTablesWorksWhenTheDatabaseIsMigrated()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken);
        await AssertNotReadyAsync(scenario);
        Assert.IsEmpty(await PostgresServer.GetContextSchemasAsync(database, TestContext.CancellationToken));

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual(0, run.ExitCode, run.Output);
        await AssertNewSeriesRunsAsync(scenario);
    }

    [TestMethod]
    public async Task LossOfTheDatabaseInterruptsTheSeriesAndAResumeCompletesIt()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        const int episodes = 200;
        const long seed = 6;
        scenario.Brain.Fails = key => key.Number is 2 or 4 ? new InvalidOperationException("planned failure") : null;
        scenario.Brain.Holds = key => key.Number > 100;
        var series = await scenario.StartSeriesAsync(episodes, seed, threads: 4);
        await scenario.Host.WaitForSeriesAsync(
            series.Id, item => item is { Done: 100, Failed: 2 }, TestContext.CancellationToken);

        await server.StopAsync(TestContext.CancellationToken);
        try
        {
            // More results, which cannot be saved.
            scenario.Brain.Release(key => key.Number > 150);
            await SeriesHost.WaitUntilAsync(
                async () => (await scenario.SendAsync(HttpMethod.Post, "/0/stop") == HttpStatusCode.ServiceUnavailable
                    && Count(scenario, "The database is lost") == 1, "The loss is not noticed."),
                TestContext.CancellationToken);
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }

        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);

        // Reading works for everybody at once, not only for the first request after the loss.
        var reads = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => scenario.SendAsync(HttpMethod.Get, "")));
        Assert.IsTrue(reads.All(status => status == HttpStatusCode.OK), string.Join(", ", reads));
        var interrupted = await scenario.GetAsync(series.Id);
        Assert.AreEqual(("Interrupted", 98, 2, null), (
            interrupted.State, interrupted.Won + interrupted.Lost, interrupted.Failed, interrupted.FailureReason));
        Assert.HasCount(98, await scenario.GetSavedNumbersAsync(series.Id));
        Assert.AreEqual(1, Count(scenario, "The database is lost"));

        // Logged after the next choice of a series, so shortly after commands are accepted again.
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((Count(scenario, "The database is back") == 1, "The database is not reported as back.")),
            TestContext.CancellationToken);

        scenario.Brain.Fails = _ => null;
        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{series.Id}/resume"));
        var completed = await scenario.WaitForStateAsync(series.Id, "Completed");
        Assert.AreEqual((episodes, 0), (completed.Won + completed.Lost, completed.Failed));
        Assert.AreSequenceEqual(Enumerable.Range(1, episodes), await scenario.GetSavedNumbersAsync(series.Id));
    }

    /// <summary>
    /// Spec 0013: the training has no resume, so it has failed; what it had saved stays. The actor only stays, so an episode
    /// always has 150 steps and a stage 13 whole ones in each of its 8 games with 2,048 steps.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task LossOfTheDatabaseFailsTheTrainingAndTheNextOneRuns(int stage)
    {
        const int stay = 5;
        const long episodesOfAStage = 8 * 13;
        var model = await File.ReadAllBytesAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-r3.onnx"), TestContext.CancellationToken);
        var trainings = 0;
        var isHeld = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            var isFirst = ++trainings == 1;
            var stages = 0;
            return call.PlayAsync(model, (_, _) => stay, async message =>
            {
                stages += message.StartStage is null ? 0 : 1;
                if (isFirst && stages == stage)
                {
                    isHeld.TrySetResult();
                    await release.Task.WaitAsync(call.CancellationToken);
                }

                return false;
            });
        });
        await using var scenario = await SeriesScenario.StartAsync(
            server, TestContext.CancellationToken, new Dictionary<string, string?> { ["Trainer:Address"] = trainer.Address });
        foreach (var stages in new[] { 2, 1 })
        {
            var training = new StartTrainingDto
            {
                LargestMap = 10 * stages,
                VisionRadius = 3,
                ActorSpeed = 1,
                Stages =
                [
                    .. Enumerable.Range(1, stages).Select(
                        number => new StartTrainingStageDto { Side = 10 * number, Episodes = 100, MaxTurns = 150 }),
                ],
            };
            Assert.AreEqual(HttpStatusCode.Created, (await scenario.PostAsync("/trainings", training)).Status);
        }

        await isHeld.Task.WaitAsync(TestContext.CancellationToken);
        Assert.AreEqual("Running", (await scenario.ReadAsync<TrainingDto>("/trainings/1")).State);
        Assert.AreEqual("Queued", (await scenario.ReadAsync<TrainingDto>("/trainings/2")).State);
        await server.StopAsync(TestContext.CancellationToken);
        try
        {
            release.SetResult();
            await SeriesHost.WaitUntilAsync(
                () => Task.FromResult((Count(scenario, "The database is lost") == 1, "The loss is not noticed.")),
                TestContext.CancellationToken);
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }

        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        TrainingDto? next = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                next = await scenario.ReadAsync<TrainingDto>("/trainings/2");
                return (next.Ended is not null, $"Last seen: {next}");
            },
            TestContext.CancellationToken);
        Assert.AreEqual(("Completed", episodesOfAStage), (next!.State, next.Stages[0].Episodes));
        var failed = await scenario.ReadAsync<TrainingDto>("/trainings/1");
        Assert.AreEqual(
            ("Failed", "Interrupted", stage, stage == 2),
            (failed.State, failed.Failure!.Code, failed.Failure.Stage, failed.HasUsableModel));
        Assert.AreEqual(
            stage == 1 ? ("Running", 0L, 0L) : ("NotReached", episodesOfAStage, 0L),
            (failed.Stages[0].State, failed.Stages[0].Episodes, failed.Stages[1].Episodes));
    }

    private static int Count(SeriesScenario scenario, string text) =>
        scenario.Events.Count(entry => entry.MessageTemplate.Text.StartsWith(text, StringComparison.Ordinal));

    private static async Task AssertNotReadyAsync(SeriesScenario scenario)
    {
        foreach (var (method, path) in Requests)
        {
            using var body = path.Length == 0 && method == HttpMethod.Post ? JsonContent.Create(new { episodes = 1 }) : null;
            Assert.AreEqual(
                (HttpStatusCode.ServiceUnavailable, "DatabaseNotReady"),
                await scenario.SendForCodeAsync(method, path, body),
                $"{method} {path}");
        }
    }

    private async Task AssertNewSeriesRunsAsync(SeriesScenario scenario)
    {
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        var series = await scenario.StartSeriesAsync(5);
        await scenario.WaitForStateAsync(series.Id, "Completed");
        Assert.AreEqual(1, series.Id, "None of the rejected requests has created a series.");
        Assert.AreEqual(1, Count(scenario, "The database is lost"));
    }

    private Task WaitForStartedEpisodesAsync(SeriesScenario scenario, int count) => SeriesHost.WaitUntilAsync(
        () => Task.FromResult((scenario.Brain.Started.Count == count, $"{scenario.Brain.Started.Count} have started.")),
        TestContext.CancellationToken);
}
