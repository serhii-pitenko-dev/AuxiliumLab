using System.Globalization;
using System.Net;
using Npgsql;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>Stop, resume and cancel through the API, with real transactions.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesCommandTests
{
    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task StoppedAndResumedSeriesHasTheResultsOfAnUninterruptedOne()
    {
        const int episodes = 40;
        const long seed = 77;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Holds = key => key.SeriesSeed == seed && key.Number > 20;
        var stopped = await scenario.StartSeriesAsync(episodes, seed, threads: 4);
        var second = await scenario.StartSeriesAsync(1);
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((scenario.Brain.Started.Count == 24, "Four episodes are held back.")),
            TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{stopped.Id}/stop"));

        Assert.AreEqual("Stopped", (await scenario.GetAsync(stopped.Id)).State);
        Assert.AreSequenceEqual(Enumerable.Range(1, 20), await scenario.GetSavedNumbersAsync(stopped.Id));
        await scenario.WaitForStateAsync(second.Id, "Completed");

        // Behind a series that was started later.
        scenario.Brain.Holds = _ => true;
        var third = await scenario.StartSeriesAsync(1);
        var fourth = await scenario.StartSeriesAsync(1);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{stopped.Id}/resume"));
        await scenario.WaitForStateAsync(third.Id, "Running");
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(stopped.Id, "Completed");
        Assert.AreEqual("Completed", (await scenario.GetAsync(fourth.Id)).State);
        Assert.AreSequenceEqual(
            Enumerable.Range(21, 20),
            scenario.Brain.Started.Skip(24).Where(key => key.SeriesSeed == seed).Select(key => key.Number).Order());

        var through = await scenario.StartSeriesAsync(episodes, seed);
        await scenario.WaitForStateAsync(through.Id, "Completed");
        await AssertSameResultsAsync(scenario, stopped.Id, through.Id, episodes);
    }

    [TestMethod]
    public async Task ThreadsDoNotChangeTheResults()
    {
        const int episodes = 300;
        const long seed = -5;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        var one = await scenario.StartSeriesAsync(episodes, seed, threads: 1);
        var eight = await scenario.StartSeriesAsync(episodes, seed, threads: 8);
        Assert.AreEqual(1, (await scenario.WaitForStateAsync(one.Id, "Completed")).Threads);
        Assert.AreEqual(8, (await scenario.WaitForStateAsync(eight.Id, "Completed")).Threads);

        await AssertSameResultsAsync(scenario, one.Id, eight.Id, episodes);
    }

    [TestMethod]
    [DataRow("Queued", 0)]
    [DataRow("Running", SeriesScenario.SavedResults)]
    [DataRow("Stopped", SeriesScenario.SavedResults)]
    [DataRow("Interrupted", SeriesScenario.SavedResults)]
    [DataRow("Completed", SeriesScenario.SavedResults)]
    [DataRow("Failed", SeriesScenario.SavedResults)]
    public async Task CancelledSeriesLeavesNothingButOneMessage(string state, int results)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var other = await scenario.BringToAsync("Completed");
        var otherBefore = await scenario.GetSnapshotAsync(other.Id);
        var series = await scenario.BringToAsync(state);
        Assert.HasCount(results, await scenario.GetSavedNumbersAsync(series.Id));
        var next = await scenario.StartSeriesAsync(1);

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{series.Id}"));

        Assert.IsEmpty(await scenario.GetSnapshotAsync(series.Id));
        Assert.AreEqual(
            (HttpStatusCode.NotFound, "SeriesNotFound"),
            await scenario.SendForCodeAsync(HttpMethod.Get, $"/{series.Id}"));
        var entry = Assert.ContainsSingle(GetCancelledMessages(scenario));
        Assert.AreEqual(results, GetNumber(entry, "Won") + GetNumber(entry, "Lost"));
        var message = entry.RenderMessage(CultureInfo.InvariantCulture);
        Assert.Contains($"Series {series.Id} cancelled", message);
        Assert.Contains($"seed {series.Seed}", message);
        Assert.Contains($"Episodes = {(state is "Queued" ? 1 : state is "Completed" ? 3 : 20)}", message);
        Assert.Contains($"{(state == "Failed" ? 10 : 0)} failed", message);
        Assert.Contains(
            $"{state switch { "Queued" => 1, "Completed" => 0, "Failed" => 7, _ => 17 }} left", message);
        Assert.AreSequenceEqual(otherBefore, await scenario.GetSnapshotAsync(other.Id));

        // Nothing holds the queue any more.
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(next.Id, "Completed");
        Assert.IsEmpty(await scenario.GetSnapshotAsync(series.Id));
    }

    [TestMethod]
    public async Task CancelDuringASaveLeavesNothing()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync("Running");
        await using var connection = new NpgsqlConnection(scenario.Database);
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(TestContext.CancellationToken);
        await using (var command = new NpgsqlCommand(
            $"SELECT id FROM simulation.series WHERE id = {series.Id} FOR UPDATE", connection, transaction))
        {
            await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
        }

        // Numbers up to 10 end now; their save waits for the row, the others are held back again.
        scenario.Brain.Release(key => key.Number > 10);
        await WaitForWaitingSaveAsync(scenario);

        var cancel = scenario.SendAsync(HttpMethod.Delete, $"/{series.Id}");
        Assert.IsFalse(cancel.IsCompleted);
        await transaction.RollbackAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, await cancel);
        Assert.IsEmpty(await scenario.GetSnapshotAsync(series.Id));

        // A save that came later would be done before the next series has ended.
        scenario.Brain.Release();
        var next = await scenario.StartSeriesAsync(1);
        await scenario.WaitForStateAsync(next.Id, "Completed");
        Assert.IsEmpty(await scenario.GetSnapshotAsync(series.Id));
    }

    [TestMethod]
    [DataRow("Running", "Interrupted")]
    [DataRow("Completed", "Completed")]
    public async Task DeletionThatFailsKeepsTheSeries(string state, string stateAfterwards)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync(state);
        await PostgresServer.ExecuteAsync(
            scenario.Database,
            """
            CREATE FUNCTION public.reject_deletion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'rejected by the test';
            END $$;
            CREATE TRIGGER reject_deletion BEFORE DELETE ON simulation.series
                FOR EACH ROW EXECUTE FUNCTION public.reject_deletion();
            """,
            TestContext.CancellationToken);

        Assert.AreEqual(
            (HttpStatusCode.ServiceUnavailable, "DatabaseLost"),
            await scenario.SendForCodeAsync(HttpMethod.Delete, $"/{series.Id}"));

        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        Assert.AreEqual(stateAfterwards, (await scenario.GetAsync(series.Id)).State);
        Assert.HasCount(SeriesScenario.SavedResults, await scenario.GetSavedNumbersAsync(series.Id));
        Assert.IsEmpty(GetCancelledMessages(scenario));

        await PostgresServer.ExecuteAsync(
            scenario.Database, "DROP TRIGGER reject_deletion ON simulation.series", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{series.Id}"));
    }

    [TestMethod]
    [DataRow("Queued", "resume")]
    [DataRow("Running", "resume")]
    [DataRow("Completed", "resume")]
    [DataRow("Failed", "resume")]
    [DataRow("Stopped", "stop")]
    [DataRow("Completed", "stop")]
    [DataRow("Failed", "stop")]
    public async Task CommandThatTheStateDoesNotAllowChangesNothing(string state, string command)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync(state);
        var before = await scenario.GetSnapshotAsync(series.Id);

        Assert.AreEqual(
            (HttpStatusCode.Conflict, "SeriesStateConflict"),
            await scenario.SendForCodeAsync(HttpMethod.Post, $"/{series.Id}/{command}"));

        Assert.AreSequenceEqual(before, await scenario.GetSnapshotAsync(series.Id));
    }

    [TestMethod]
    public async Task UnknownSeriesIsNotFound()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, "/99"), (HttpMethod.Delete, "/99"), (HttpMethod.Post, "/99/stop"), (HttpMethod.Post, "/99/resume"),
        })
        {
            Assert.AreEqual(
                (HttpStatusCode.NotFound, "SeriesNotFound"), await scenario.SendForCodeAsync(method, path), $"{method} {path}");
        }
    }

    [TestMethod]
    public async Task StopAllStopsTheRunningAndTheQueuedSeries()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var completed = await scenario.BringToAsync("Completed");
        var before = await scenario.GetSnapshotAsync(completed.Id);
        var running = await scenario.BringToAsync("Running");
        var queued = new[] { await scenario.StartSeriesAsync(1), await scenario.StartSeriesAsync(1) };

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/stop"));

        foreach (var series in queued.Append(running))
        {
            Assert.AreEqual("Stopped", (await scenario.GetAsync(series.Id)).State);
        }

        Assert.AreSequenceEqual([1, 2, 3], await scenario.GetSavedNumbersAsync(running.Id));
        Assert.IsFalse(scenario.Brain.Started.Any(key => queued.Any(series => series.Seed == key.SeriesSeed)));
        Assert.AreSequenceEqual(before, await scenario.GetSnapshotAsync(completed.Id));

        // Again, with nothing to stop.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/stop"));
        var next = await scenario.StartSeriesAsync(1);
        await scenario.WaitForStateAsync(next.Id, "Completed");
    }

    /// <summary>Possible after a start that was given up and committed late.</summary>
    [TestMethod]
    public async Task SeriesWithTheSameQueuePositionRunInTheOrderOfTheirIds()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        var series = new[]
        {
            await scenario.StartSeriesAsync(1), await scenario.StartSeriesAsync(1), await scenario.StartSeriesAsync(1),
        };

        // The highest id first, so that the rows lie in the table in the opposite order.
        foreach (var item in series.Reverse())
        {
            await PostgresServer.ExecuteAsync(
                scenario.Database,
                $"UPDATE simulation.series SET queue_position = 50 WHERE id = {item.Id}",
                TestContext.CancellationToken);
        }

        scenario.Brain.Release();
        await scenario.WaitForStateAsync(series[^1].Id, "Completed");
        await scenario.WaitForStateAsync(series[0].Id, "Completed");

        var seeds = series.Select(item => item.Seed).ToArray();
        Assert.AreSequenceEqual(
            seeds, scenario.Brain.Started.Select(key => key.SeriesSeed).Where(seed => seeds.Contains(seed)));
    }

    private static LogEvent[] GetCancelledMessages(SeriesScenario scenario) =>
    [
        .. scenario.Events.Where(
            entry => entry.MessageTemplate.Text.Contains("cancelled and deleted", StringComparison.Ordinal)),
    ];

    private static int GetNumber(LogEvent entry, string property) =>
        (int)((ScalarValue)entry.Properties[property]).Value!;

    private static Task WaitForWaitingSaveAsync(SeriesScenario scenario) => SeriesHost.WaitUntilAsync(
        async () =>
        {
            var waiting = await scenario.QueryAsync(
                "SELECT query FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            return (waiting.Length > 0, "No save waits for the row.");
        },
        CancellationToken.None);

    private static async Task AssertSameResultsAsync(SeriesScenario scenario, long first, long second, int episodes)
    {
        const string columns = "number, outcome, turns, steps, blocked_steps";
        const string table = "simulation.episode_results";
        Assert.AreSequenceEqual(Enumerable.Range(1, episodes), await scenario.GetSavedNumbersAsync(first));
        Assert.HasCount(episodes, await scenario.GetSavedNumbersAsync(second));
        Assert.IsEmpty(await scenario.QueryAsync(
            $"""
            SELECT number::text FROM (
                SELECT {columns} FROM {table} WHERE series_id = {first}
                EXCEPT SELECT {columns} FROM {table} WHERE series_id = {second}) difference
            """));
    }
}
