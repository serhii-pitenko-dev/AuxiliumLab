using System.Net;
using System.Net.Sockets;
using Npgsql;

namespace AiSandBox.IntegrationTests;

[TestClass]
public sealed class MigrationRunnerTests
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
    public async Task EmptyDatabaseGetsBothSchemasWithTheirOwnHistory()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual(0, run.ExitCode, run.Output);
        Assert.AreEqual(10, run.GetApplied("Simulation"), run.Output);
        Assert.AreEqual(1, run.GetApplied("Statistics"), run.Output);
        Assert.AreSequenceEqual(["simulation", "statistics"], await GetSchemasAsync(database));
        Assert.HasCount(10, await GetHistoryAsync(database, "simulation"));
        Assert.HasCount(1, await GetHistoryAsync(database, "statistics"));
        Assert.IsEmpty(await PostgresServer.QueryAsync(
            database, "SELECT tablename::text FROM pg_tables WHERE schemaname = 'public'", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task MigratedDatabaseIsNotChanged()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        var first = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);
        Assert.AreEqual(0, first.ExitCode, first.Output);
        var simulation = await GetHistoryAsync(database, "simulation");
        var statistics = await GetHistoryAsync(database, "statistics");

        var second = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual(0, second.ExitCode, second.Output);
        Assert.AreEqual(0, second.GetApplied("Simulation"), second.Output);
        Assert.AreEqual(0, second.GetApplied("Statistics"), second.Output);
        Assert.AreSequenceEqual(simulation, await GetHistoryAsync(database, "simulation"));
        Assert.AreSequenceEqual(statistics, await GetHistoryAsync(database, "statistics"));
    }

    [TestMethod]
    public async Task UnreachableDatabaseFailsWithTheReason()
    {
        var port = GetClosedPort();
        var password = NewSecret();

        var run = await MigrationRunner.RunAsync(
            $"Host=127.0.0.1;Port={port};Database=d;Username=u;Password={password}", TestContext.CancellationToken);

        AssertFailed(run, reason: $"127.0.0.1:{port}", password);
    }

    [TestMethod]
    public async Task WrongPasswordFailsWithTheReason()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        var wrongPassword = NewSecret();

        var run = await MigrationRunner.RunAsync(
            new NpgsqlConnectionStringBuilder(database) { Password = wrongPassword }.ConnectionString,
            TestContext.CancellationToken);

        AssertFailed(run, reason: PostgresErrorCodes.InvalidPassword, wrongPassword, server.Password);
    }

    [TestMethod]
    public async Task MalformedConnectionStringFailsWithoutItsContent()
    {
        var password = NewSecret();
        var invalidPort = NewSecret();

        var run = await MigrationRunner.RunAsync(
            $"Host=127.0.0.1;Port={invalidPort};Database=d;Username=u;Password={password}", TestContext.CancellationToken);

        AssertFailed(run, reason: "ConnectionStrings:AiSandBox", password, invalidPort);
    }

    [TestMethod]
    public async Task FailedStatisticsMigrationKeepsSimulationAndIsAppliedByTheNextRun()
    {
        const string cause = "blocked by the test";
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await PostgresServer.ExecuteAsync(
            database,
            $"""
            CREATE FUNCTION public.reject_statistics() RETURNS event_trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF EXISTS (
                    SELECT FROM pg_event_trigger_ddl_commands()
                    WHERE schema_name = 'statistics' OR object_identity = 'statistics')
                THEN
                    RAISE EXCEPTION '{cause}';
                END IF;
            END $$;
            CREATE EVENT TRIGGER reject_statistics ON ddl_command_end EXECUTE FUNCTION public.reject_statistics();
            """,
            TestContext.CancellationToken);

        var failed = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        AssertFailed(failed, reason: cause, server.Password);
        Assert.Contains("Statistics", failed.Output);
        Assert.AreEqual(10, failed.GetApplied("Simulation"), failed.Output);
        Assert.IsNull(failed.GetApplied("Statistics"), failed.Output);
        Assert.AreSequenceEqual(["simulation"], await GetSchemasAsync(database));
        var simulation = await GetHistoryAsync(database, "simulation");
        Assert.HasCount(10, simulation);

        await PostgresServer.ExecuteAsync(
            database, "DROP EVENT TRIGGER reject_statistics", TestContext.CancellationToken);
        var repeated = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual(0, repeated.ExitCode, repeated.Output);
        Assert.AreEqual(0, repeated.GetApplied("Simulation"), repeated.Output);
        Assert.AreEqual(1, repeated.GetApplied("Statistics"), repeated.Output);
        Assert.AreSequenceEqual(simulation, await GetHistoryAsync(database, "simulation"));
        Assert.HasCount(1, await GetHistoryAsync(database, "statistics"));
    }

    private static void AssertFailed(MigrationRunner run, string reason, params string[] secrets)
    {
        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret, run.Output);
        }

        Assert.AreEqual(1, run.ExitCode, run.Output);
        Assert.Contains(reason, run.Output);
    }

    private Task<string[]> GetSchemasAsync(string database) =>
        PostgresServer.GetContextSchemasAsync(database, TestContext.CancellationToken);

    /// <summary>With xmin (the transaction that wrote the row), so a rewritten row differs too.</summary>
    private Task<string[]> GetHistoryAsync(string database, string schema) =>
        PostgresServer.QueryAsync(
            database,
            $"""SELECT concat_ws(' ', "MigrationId", "ProductVersion", xmin) FROM {schema}."__EFMigrationsHistory" ORDER BY 1""",
            TestContext.CancellationToken);

    private static string NewSecret() => $"s3cr3t-{Guid.NewGuid():N}";

    private static int GetClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
