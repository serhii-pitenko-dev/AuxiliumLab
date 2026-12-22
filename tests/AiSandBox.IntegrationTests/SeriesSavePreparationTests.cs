using System.Globalization;
using System.Net;
using Npgsql;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Big saves use prepared statements, which stay with the pooled connection. The connection itself tells what is
/// prepared: a trigger notes it for every INSERT. The clock stands still, so a save starts only when 1,000 results wait or
/// at the end of the series, and never because of the time.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesSavePreparationTests
{
    /// <summary>The most results of one save.</summary>
    private const int BatchSize = 1000;

    /// <summary>The time in the spec after which a save without an answer is given up, written a second time on purpose.</summary>
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromSeconds(30);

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

    /// <summary>Without the preparation everything else still works, only slower (TD-1, AC-19).</summary>
    [TestMethod]
    public async Task ResultsAreSavedWithOneStatementThatStaysPrepared()
    {
        const int episodes = (2 * BatchSize) + 500;
        await using var scenario = await StartScenarioAsync(new RetryClock());

        await scenario.WaitForStateAsync((await scenario.StartSeriesAsync(episodes, threads: 4)).Id, "Completed");

        var inserts = await GetInsertsAsync(scenario);
        Assert.HasCount(episodes, inserts);
        AssertPrepared(inserts);
    }

    /// <summary>
    /// After a save that failed, later saves on the same pool work and are prepared, and nothing of the failed one is saved.
    /// </summary>
    /// <param name="failure">How the save fails.</param>
    /// <param name="preparing">It fails while its statement is prepared; otherwise at its 500th result.</param>
    /// <param name="saved">The results saved before. 0: the statement was never prepared on this connection.</param>
    [TestMethod]
    [DataRow("rejected", true, 0)]
    [DataRow("rejected", false, 0)]
    [DataRow("rejected", false, BatchSize)]
    [DataRow("cancelled", true, 0)]
    [DataRow("cancelled", false, 0)]
    [DataRow("cancelled", false, BatchSize)]
    [DataRow("closed", true, 0)]
    [DataRow("closed", false, 0)]
    [DataRow("closed", false, BatchSize)]
    public async Task FailedSaveDoesNoHarmToLaterSaves(string failure, bool preparing, int saved)
    {
        const int episodes = 3 * BatchSize;
        var clock = new RetryClock();
        await using var scenario = await StartScenarioAsync(clock);
        scenario.Brain.Holds = key => key.Number > saved;
        var id = (await scenario.StartSeriesAsync(episodes, threads: 4)).Id;
        await scenario.Host.WaitForSeriesAsync(
            id, series => series.State == "Running" && series.Done == saved, TestContext.CancellationToken);

        // The next save has exactly the next 1,000 results.
        if (failure == "rejected")
        {
            await scenario.ExecuteAsync(preparing
                ? "ALTER TABLE simulation.episode_results RENAME COLUMN shortest_path TO renamed"
                : GetTriggerInTheMiddle("RAISE EXCEPTION 'rejected by the test'"));
            scenario.Brain.Release(key => key.Number > saved + BatchSize);
            await WaitForMessageAsync(scenario, "The database is lost");
        }
        else
        {
            await FailWhileWaitingAsync();
        }

        if (!preparing)
        {
            await scenario.ExecuteAsync("DROP TRIGGER in_the_middle ON simulation.episode_results");
        }
        else if (failure == "rejected")
        {
            await scenario.ExecuteAsync("ALTER TABLE simulation.episode_results RENAME COLUMN renamed TO shortest_path");
        }

        await WaitForRecoveryAsync();

        Assert.AreEqual(("Interrupted", saved), await GetStateAsync());
        Assert.AreSequenceEqual(Enumerable.Range(1, saved), await scenario.GetSavedNumbersAsync(id));
        var before = await GetInsertsAsync(scenario);

        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        await scenario.WaitForStateAsync(id, "Completed");

        // And a whole series after it.
        await scenario.WaitForStateAsync((await scenario.StartSeriesAsync(episodes, threads: 4)).Id, "Completed");

        Assert.AreEqual(("Completed", episodes), await GetStateAsync());
        Assert.AreSequenceEqual(Enumerable.Range(1, episodes), await scenario.GetSavedNumbersAsync(id));
        Assert.ContainsSingle(scenario.Events.Where(
            entry => entry.MessageTemplate.Text.StartsWith("The database is lost", StringComparison.Ordinal)));
        var after = (await GetInsertsAsync(scenario))[before.Length..];
        Assert.HasCount((2 * episodes) - saved, after);
        AssertPrepared(after);

        // Not checked for "cancelled": the driver may close a connection whose cancellation takes long.
        if (saved > 0 && failure != "cancelled")
        {
            Assert.AreEqual(failure == "rejected", after[0].Session == before[^1].Session);
        }

        async Task FailWhileWaitingAsync()
        {
            if (!preparing)
            {
                await scenario.ExecuteAsync(GetTriggerInTheMiddle("PERFORM pg_advisory_xact_lock(1)"));
            }

            // A pool of its own: a plain connection would take the only one of Host.
            await using var dataSource = NpgsqlDataSource.Create(scenario.Database);
            await using var connection = await dataSource.OpenConnectionAsync(TestContext.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.CancellationToken);
            await using (var command = new NpgsqlCommand(
                preparing ? "LOCK TABLE simulation.episode_results IN SHARE MODE" : "SELECT pg_advisory_xact_lock(1)",
                connection,
                transaction))
            {
                await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
            }

            scenario.Brain.Release(key => key.Number > saved + BatchSize);
            await scenario.WaitForBlockedAsync("INSERT INTO simulation.episode_results");
            if (failure == "cancelled")
            {
                clock.Advance(AnswerLimit);
            }
            else
            {
                Assert.HasCount(1, await scenario.QueryAsync(
                    """
                    SELECT pg_terminate_backend(pid)::text FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock'
                    """));
            }

            await WaitForMessageAsync(scenario, "The database is lost");

            // The save must end by itself, not because the lock is released.
            await SeriesHost.WaitUntilAsync(
                async () => ((await scenario.QueryAsync(
                    "SELECT query FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'"))
                    .Length == 0, "The save still waits."),
                TestContext.CancellationToken);
            await transaction.RollbackAsync(TestContext.CancellationToken);
        }

        async Task WaitForRecoveryAsync()
        {
            var moved = 0;
            await SeriesHost.WaitUntilAsync(
                () =>
                {
                    if (clock.Pauses > moved)
                    {
                        moved = clock.Pauses;
                        clock.Advance(RetryClock.RetryInterval);
                    }

                    return Task.FromResult((HasMessage(scenario, "The database is back"), $"{moved} pauses, not back."));
                },
                TestContext.CancellationToken);
        }

        async Task<(string, int)> GetStateAsync()
        {
            var series = await scenario.GetAsync(id);
            return (series.State, series.Won + series.Lost);
        }
    }

    /// <summary>
    /// Every INSERT ran as a prepared statement, and it was prepared only once: its counter goes on over all saves of the
    /// connection.
    /// </summary>
    private static void AssertPrepared(IReadOnlyList<Insert> inserts)
    {
        var unprepared = inserts.Count(insert => insert.Uses is null);
        Assert.AreEqual(0, unprepared, $"{unprepared} of {inserts.Count} results were saved without a prepared statement.");
        Assert.ContainsSingle(inserts.Select(insert => insert.Session).Distinct());
        Assert.AreSequenceEqual(
            Enumerable.Range(inserts[0].Uses!.Value, inserts.Count), inserts.Select(insert => insert.Uses!.Value));
    }

    /// <summary>In the order in which they ran.</summary>
    private static async Task<Insert[]> GetInsertsAsync(SeriesScenario scenario) =>
    [
        .. (await scenario.QueryAsync("SELECT concat(session, ' ', uses) FROM public.inserts ORDER BY number"))
            .Select(row => row.Split(' '))
            .Select(row => new Insert(
                int.Parse(row[0], CultureInfo.InvariantCulture),
                row[1].Length == 0 ? null : int.Parse(row[1], CultureInfo.InvariantCulture))),
    ];

    /// <summary>Runs before the 500th result of the save.</summary>
    private static string GetTriggerInTheMiddle(string statement) =>
        $"""
        CREATE FUNCTION public.in_the_middle() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            {statement};
            RETURN NEW;
        END $$;
        CREATE TRIGGER in_the_middle BEFORE INSERT ON simulation.episode_results
            FOR EACH ROW WHEN (NEW.number % 1000 = 500) EXECUTE FUNCTION public.in_the_middle();
        """;

    private static bool HasMessage(SeriesScenario scenario, string text) =>
        scenario.Events.Any(entry => entry.MessageTemplate.Text.StartsWith(text, StringComparison.Ordinal));

    private Task WaitForMessageAsync(SeriesScenario scenario, string text) => SeriesHost.WaitUntilAsync(
        () => Task.FromResult((HasMessage(scenario, text), $"No message '{text}'.")), TestContext.CancellationToken);

    /// <summary>The database notes for every INSERT of results how often its statement was used as a prepared one.</summary>
    private async Task<SeriesScenario> StartScenarioAsync(RetryClock clock)
    {
        var scenario = await SeriesScenario.StartAsync(
            server, TestContext.CancellationToken, clock: clock, oneConnection: true);
        try
        {
            await scenario.ExecuteAsync(
                """
                CREATE TABLE public.inserts (number bigserial, session int, uses bigint);
                CREATE FUNCTION public.note_insert() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    INSERT INTO public.inserts (session, uses)
                    SELECT pg_backend_pid(), sum(generic_plans + custom_plans)
                    FROM pg_prepared_statements WHERE statement = current_query();
                    RETURN NULL;
                END $$;
                CREATE TRIGGER note_insert AFTER INSERT ON simulation.episode_results
                    FOR EACH STATEMENT EXECUTE FUNCTION public.note_insert();
                """);
            return scenario;
        }
        catch
        {
            await scenario.DisposeAsync();
            throw;
        }
    }

    /// <param name="Session">The process of the server that belongs to the connection.</param>
    /// <param name="Uses">Of the prepared statement, this one included. Null: not prepared.</param>
    private readonly record struct Insert(int Session, int? Uses);
}
