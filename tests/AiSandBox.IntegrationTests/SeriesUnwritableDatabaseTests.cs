using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AiSandBox.Api.Dtos;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>A database that can be read but not written while a series is queued.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesUnwritableDatabaseTests
{
    private const int Episodes = 5;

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
        // The first try can meet a connection that the repair has closed.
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
