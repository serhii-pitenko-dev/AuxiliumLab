using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AiSandBox.Api.Dtos;
using Npgsql;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>The database answers, but does not save the start of a series or a command.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesUnwritableDatabaseTests
{
    private const int Episodes = 5;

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

    [TestMethod]
    public async Task QueuedSeriesInAReadOnlyDatabaseRunsAfterTheRepair()
    {
        var clock = new RetryClock();
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken, clock: clock);
        scenario.Brain.Holds = _ => true;
        var first = await scenario.StartSeriesAsync(1, threads: 1);
        await scenario.WaitForStateAsync(first.Id, "Running");
        var queued = await scenario.StartSeriesAsync(Episodes, threads: 2);
        await scenario.StopHostAsync();
        await PostgresServer.ExecuteAsync(
            scenario.Database, $"DELETE FROM simulation.series WHERE id = {first.Id}", TestContext.CancellationToken);
        await server.SetReadOnlyAsync(scenario.Database, readOnly: true, TestContext.CancellationToken);
        scenario.Brain.Release();

        scenario.StartHost();
        await AssertTriesWithPausesAsync(scenario, clock, queued.Id);

        await server.SetReadOnlyAsync(scenario.Database, readOnly: false, TestContext.CancellationToken);
        await AssertRunsAfterTheRepairAsync(scenario, clock, queued);
    }

    /// <summary>Only the start of the series is rejected, and the database counts the tries itself.</summary>
    [TestMethod]
    public async Task SeriesWhoseStartIsRejectedRunsAfterTheRepair()
    {
        var clock = new RetryClock();
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken, clock: clock);

        // A sequence keeps its value when the transaction is rolled back. State 2 is Running.
        await PostgresServer.ExecuteAsync(
            scenario.Database,
            """
            CREATE SEQUENCE public.tries;
            CREATE FUNCTION public.reject_start() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                PERFORM nextval('public.tries');
                RAISE EXCEPTION 'rejected by the test';
            END $$;
            CREATE TRIGGER reject_start BEFORE UPDATE ON simulation.series
                FOR EACH ROW WHEN (NEW.state = 2) EXECUTE FUNCTION public.reject_start();
            """,
            TestContext.CancellationToken);
        var queued = await scenario.StartSeriesAsync(Episodes, threads: 2);

        var tries = await AssertTriesWithPausesAsync(scenario, clock, queued.Id);
        Assert.AreSequenceEqual(
            [tries.ToString(CultureInfo.InvariantCulture)],
            await scenario.QueryAsync("SELECT last_value::text FROM public.tries"));

        await PostgresServer.ExecuteAsync(
            scenario.Database, "DROP TRIGGER reject_start ON simulation.series", TestContext.CancellationToken);
        await AssertRunsAfterTheRepairAsync(scenario, clock, queued);
    }

    /// <summary>A command that could not be saved with nothing queued does not hide the next loss (RV-9).</summary>
    /// <param name="noticedByCommand">Otherwise the worker notices the second loss when it looks by itself.</param>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LossAfterARejectedCommandIsReportedToo(bool noticedByCommand)
    {
        var clock = new RetryClock();
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken, clock: clock);
        await PostgresServer.ExecuteAsync(
            scenario.Database,
            """
            CREATE FUNCTION public.reject_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'rejected by the test';
            END $$;
            CREATE TRIGGER reject_insert BEFORE INSERT ON simulation.series
                FOR EACH ROW EXECUTE FUNCTION public.reject_insert();
            """,
            TestContext.CancellationToken);

        Assert.AreEqual((HttpStatusCode.ServiceUnavailable, "DatabaseLost"), await SendStartAsync(scenario));
        await WaitForLossesAsync(scenario, clock: null, "lost", "back");
        await PostgresServer.ExecuteAsync(
            scenario.Database, "DROP TRIGGER reject_insert ON simulation.series", TestContext.CancellationToken);
        Assert.IsEmpty(await scenario.QueryAsync("SELECT id::text FROM simulation.series"));

        await server.StopAsync(TestContext.CancellationToken);
        try
        {
            if (noticedByCommand)
            {
                Assert.AreEqual(HttpStatusCode.ServiceUnavailable, (await SendStartAsync(scenario)).Status);
                Assert.HasCount(3, GetWarnings(scenario));
            }

            await WaitForLossesAsync(scenario, clock, "lost", "back", "lost");
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }

        await WaitForLossesAsync(scenario, clock, "lost", "back", "lost", "back");
        var next = await scenario.StartSeriesAsync(Episodes, threads: 1);
        await scenario.WaitForStateAsync(next.Id, "Completed");
        await WaitForLossesAsync(scenario, clock: null, "lost", "back", "lost", "back");
    }

    /// <summary>
    /// A start that was given up is committed while the worker, which has read the series as queued, starts it again. The
    /// second start is rejected by the version of the row, and the next series does not overtake (RV-10).
    /// </summary>
    [TestMethod]
    public async Task StartCommittedDuringTheNextStartDoesNotLetASecondSeriesRun()
    {
        var clock = new RetryClock();
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken, clock: clock);
        scenario.Brain.Holds = _ => true;
        var first = await scenario.StartSeriesAsync(1, threads: 1);
        await scenario.WaitForStateAsync(first.Id, "Running");
        var late = await scenario.StartSeriesAsync(1, threads: 1);
        var second = await scenario.StartSeriesAsync(1, threads: 1);

        // Every update of a row, also one that changes nothing.
        await PostgresServer.ExecuteAsync(
            scenario.Database,
            """
            CREATE TABLE public.updates (number bigserial, series_id bigint, state int);
            CREATE FUNCTION public.note_update() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                INSERT INTO public.updates (series_id, state) VALUES (NEW.id, NEW.state);
                RETURN NULL;
            END $$;
            CREATE TRIGGER note_update AFTER UPDATE ON simulation.series
                FOR EACH ROW EXECUTE FUNCTION public.note_update();
            """,
            TestContext.CancellationToken);
        var secondVersion = await GetSecondVersionAsync();

        // The transaction of the test is the start that was given up. State 2 is Running.
        await using (var dataSource = NpgsqlDataSource.Create(scenario.Database))
        {
            await using var connection = await dataSource.OpenConnectionAsync(TestContext.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.CancellationToken);
            await using var start = new NpgsqlCommand(
                $"UPDATE simulation.series SET state = 2, used_threads = 1, first_started = now() WHERE id = {late.Id}",
                connection,
                transaction);
            Assert.AreEqual(1, await start.ExecuteNonQueryAsync(TestContext.CancellationToken));
            scenario.Brain.Release();
            await SeriesHost.WaitUntilAsync(
                async () =>
                {
                    var waiting = await scenario.QueryAsync(
                        """
                        SELECT query FROM pg_stat_activity
                        WHERE datname = current_database() AND wait_event_type = 'Lock'
                            AND query LIKE '%UPDATE simulation.series%'
                        """);
                    return (waiting.Length == 1, $"{waiting.Length} updates wait for the row.");
                },
                TestContext.CancellationToken);
            await transaction.CommitAsync(TestContext.CancellationToken);
        }

        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((clock.Pauses == 1, $"{clock.Pauses} pauses after the rejected start.")),
            TestContext.CancellationToken);
        Assert.AreEqual("Running", (await scenario.GetAsync(late.Id)).State);
        Assert.AreEqual("Queued", (await scenario.GetAsync(second.Id)).State);
        clock.Advance(RetryClock.RetryInterval);

        // The last warning comes after the choice that follows the recovery.
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((GetWarnings(scenario).Length >= 3, string.Join("; ", GetWarnings(scenario)))),
            TestContext.CancellationToken);
        var warnings = GetWarnings(scenario);
        Assert.HasCount(3, warnings);
        Assert.StartsWith("The database is lost", warnings[0]);
        Assert.StartsWith($"Series {late.Id} interrupted", warnings[1]);
        Assert.StartsWith("The database is back", warnings[2]);
        string[] interrupted = [$"{late.Id} Running", $"{late.Id} Interrupted"];
        Assert.AreSequenceEqual(interrupted, await GetUpdatesAsync());
        Assert.AreSequenceEqual(secondVersion, await GetSecondVersionAsync());
        Assert.HasCount(1, scenario.Brain.Started);

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{late.Id}/resume"));
        await scenario.WaitForStateAsync(second.Id, "Completed");
        Assert.AreSequenceEqual(
            [
                .. interrupted,
                $"{late.Id} Queued",
                $"{late.Id} Running",
                $"{late.Id} Completed",
                $"{second.Id} Running",
                $"{second.Id} Completed",
            ],
            await GetUpdatesAsync());
        Assert.AreSequenceEqual([1], await scenario.GetSavedNumbersAsync(late.Id));
        Assert.AreSequenceEqual([1], await scenario.GetSavedNumbersAsync(second.Id));

        Task<string[]> GetUpdatesAsync() => scenario.QueryAsync(
            $"""
            SELECT concat(series_id, ' ', (ARRAY['Queued', 'Running', 'Stopped', 'Interrupted', 'Completed'])[state])
            FROM public.updates WHERE series_id <> {first.Id} ORDER BY number
            """);

        Task<string[]> GetSecondVersionAsync() =>
            scenario.QueryAsync($"SELECT xmin::text FROM simulation.series WHERE id = {second.Id}");
    }

    private static async Task<(HttpStatusCode Status, string? Code)> SendStartAsync(SeriesScenario scenario)
    {
        using var body = JsonContent.Create(new { episodes = 1 });
        return await scenario.SendForCodeAsync(HttpMethod.Post, "", body);
    }

    /// <summary>
    /// Waits until the warnings are exactly these. While one is missing, the clock moves each time the worker waits; null: it stands still.
    /// </summary>
    private async Task WaitForLossesAsync(SeriesScenario scenario, RetryClock? clock, params string[] expected)
    {
        var (pauses, idleWaits) = (0, 0);
        await SeriesHost.WaitUntilAsync(
            () =>
            {
                var warnings = GetWarnings(scenario);
                if (clock is not null && warnings.Length < expected.Length)
                {
                    if (clock.IdleWaits > idleWaits)
                    {
                        idleWaits = clock.IdleWaits;
                        clock.Advance(RetryClock.IdleInterval);
                    }
                    else if (clock.Pauses > pauses)
                    {
                        pauses = clock.Pauses;
                        clock.Advance(RetryClock.RetryInterval);
                    }
                }

                var met = warnings.Length == expected.Length && warnings.Zip(expected).All(
                    pair => pair.First.StartsWith($"The database is {pair.Second}", StringComparison.Ordinal));
                return Task.FromResult((met, $"Warnings: {string.Join("; ", warnings)}"));
            },
            TestContext.CancellationToken);
    }

    /// <summary>Returns the number of tries. The clock stands still in between, so without a pause this would not end.</summary>
    private async Task<int> AssertTriesWithPausesAsync(SeriesScenario scenario, RetryClock clock, long id)
    {
        const int tries = 4;
        for (var count = 1; count <= tries; count++)
        {
            await SeriesHost.WaitUntilAsync(
                () => Task.FromResult((clock.Pauses >= count, $"{clock.Pauses} pauses instead of {count}.")),
                TestContext.CancellationToken);

            using var body = JsonContent.Create(new { episodes = 1 });
            Assert.AreEqual(
                (HttpStatusCode.ServiceUnavailable, "DatabaseNotReady"),
                await scenario.SendForCodeAsync(HttpMethod.Post, "", body));
            Assert.AreEqual("Queued", (await scenario.GetAsync(id)).State);
            Assert.AreEqual(count, clock.Pauses);
            if (count < tries)
            {
                clock.Advance(RetryClock.RetryInterval);
            }
        }

        Assert.StartsWith("The database is lost", Assert.ContainsSingle(GetWarnings(scenario)));
        Assert.IsEmpty(scenario.Brain.Started.Where(key => key.Number > 1));
        return tries;
    }

    /// <summary>Without a restart of Host.</summary>
    private async Task AssertRunsAfterTheRepairAsync(SeriesScenario scenario, RetryClock clock, SeriesStartedDto series)
    {
        // The clock moves once for each pause of the worker.
        var moved = 0;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                if (clock.Pauses > moved)
                {
                    moved = clock.Pauses;
                    clock.Advance(RetryClock.RetryInterval);
                }

                var state = (await scenario.GetAsync(series.Id)).State;
                return (state == "Completed", $"The series is {state} after {clock.Pauses} pauses.");
            },
            TestContext.CancellationToken);

        Assert.AreSequenceEqual(Enumerable.Range(1, Episodes), await scenario.GetSavedNumbersAsync(series.Id));
        var warnings = GetWarnings(scenario);
        Assert.HasCount(2, warnings, string.Join("; ", warnings));
        Assert.StartsWith("The database is back", warnings[1]);

        // Commands work again too.
        var next = await scenario.StartSeriesAsync(1, threads: 1);
        await scenario.WaitForStateAsync(next.Id, "Completed");
        Assert.HasCount(2, GetWarnings(scenario));
    }

    /// <summary>Warnings and errors of Simulation, not those of the requests.</summary>
    private static string[] GetWarnings(SeriesScenario scenario) =>
    [
        .. scenario.Events
            .Where(entry => entry.Level >= LogEventLevel.Warning
                && entry.Properties.TryGetValue("SourceContext", out var source)
                && source is ScalarValue { Value: string name }
                && name.StartsWith("AiSandBox.Simulation", StringComparison.Ordinal))
            .Select(entry => entry.RenderMessage(CultureInfo.InvariantCulture)),
    ];
}
