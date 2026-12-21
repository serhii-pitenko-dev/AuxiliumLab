using System.Diagnostics;
using System.Net;
using AiSandBox.Tests.Shared;
using Npgsql;

namespace AiSandBox.IntegrationTests;

// Not parallel: see HealthTestHost.
[TestClass]
[DoNotParallelize]
public sealed class DatabaseHealthTests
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
    public async Task ReachableDatabaseIsHealthyAndStaysEmpty()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await using var host = HealthTestHost.WithConnectionString(database);
        using var client = host.CreateClient();

        await AssertHealthyAsync(client, "/api/health");
        await AssertHealthyAsync(client, "/api/health/database");

        Assert.IsEmpty(await PostgresServer.GetContextSchemasAsync(database, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task WrongPasswordIsUnhealthy()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        var wrongPassword = $"s3cr3t-{Guid.NewGuid():N}";
        await using var host = HealthTestHost.WithConnectionString(
            new NpgsqlConnectionStringBuilder(database) { Password = wrongPassword }.ConnectionString);

        await host.AssertDatabaseUnhealthyAsync([wrongPassword, server.Password], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task DatabaseThatStopsAnsweringIsUnhealthyWithinTheLimit()
    {
        // Its own container, because it is paused.
        await using var pausedServer = await PostgresServer.StartAsync(TestContext.CancellationToken);
        var database = await pausedServer.CreateDatabaseAsync(TestContext.CancellationToken);
        await using var host = HealthTestHost.WithConnectionString(database);
        using var client = host.CreateClient();
        await AssertHealthyAsync(client, "/api/health/database");

        await pausedServer.PauseAsync(TestContext.CancellationToken);
        try
        {
            var stopwatch = Stopwatch.StartNew();
            await HealthTestHost.AssertResponseAsync(
                client,
                "/api/health/database",
                HttpStatusCode.ServiceUnavailable,
                HealthTestHost.UnhealthyBody,
                TestContext.CancellationToken);

            Assert.IsLessThanOrEqualTo(TimeSpan.FromSeconds(6), stopwatch.Elapsed);
        }
        finally
        {
            await pausedServer.UnpauseAsync(CancellationToken.None);
        }
    }

    private Task AssertHealthyAsync(HttpClient client, string path) =>
        HealthTestHost.AssertResponseAsync(
            client, path, HttpStatusCode.OK, HealthTestHost.HealthyBody, TestContext.CancellationToken);
}
