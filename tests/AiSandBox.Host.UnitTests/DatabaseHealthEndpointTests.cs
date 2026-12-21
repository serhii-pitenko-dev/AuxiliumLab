using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using AiSandBox.Tests.Shared;

namespace AiSandBox.Host.UnitTests;

// Not parallel: see HealthTestHost.
[TestClass]
[DoNotParallelize]
public sealed class DatabaseHealthEndpointTests
{
    private const string Secret = "s3cr3t-5f0c";

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task MissingConnectionStringIsUnhealthy()
    {
        await using var host = HealthTestHost.WithoutConnectionString();

        await host.AssertDatabaseUnhealthyAsync([], TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow($"Host=127.0.0.1;Port={Secret};Username=u;Password={Secret}", DisplayName = "Invalid port")]
    [DataRow($"Host=127.0.0.1;{Secret}=1", DisplayName = "Unknown keyword")]
    [DataRow($"postgresql://u:{Secret}@127.0.0.1/db", DisplayName = "URI")]
    [DataRow($"Username=u;Password={Secret}", DisplayName = "No host")]
    public async Task MalformedConnectionStringIsUnhealthy(string connectionString)
    {
        await using var host = HealthTestHost.WithConnectionString(connectionString);

        await host.AssertDatabaseUnhealthyAsync([Secret], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task UnreachableDatabaseIsUnhealthy()
    {
        await using var host = HealthTestHost.WithConnectionString(
            $"Host=127.0.0.1;Port={GetClosedPort()};Username=u;Password={Secret}");

        await host.AssertDatabaseUnhealthyAsync([Secret], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task UnresolvableHostNameIsUnhealthy()
    {
        // The top-level domain .invalid never resolves (RFC 2606).
        await using var host = HealthTestHost.WithConnectionString(
            $"Host=no-such-host.invalid;Username=u;Password={Secret}");

        await host.AssertDatabaseUnhealthyAsync([Secret], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ServerThatNeverAnswersIsUnhealthyWithinTheLimit()
    {
        // The operating system accepts the connection; nothing ever reads from it or answers.
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;
        await using var host = HealthTestHost.WithConnectionString(
            $"Host=127.0.0.1;Port={port};Username=u;Password={Secret}");
        using var client = host.CreateClient();

        var stopwatch = Stopwatch.StartNew();
        await HealthTestHost.AssertResponseAsync(
            client,
            "/api/health/database",
            HttpStatusCode.ServiceUnavailable,
            HealthTestHost.UnhealthyBody,
            TestContext.CancellationToken);

        Assert.IsLessThanOrEqualTo(TimeSpan.FromSeconds(6), stopwatch.Elapsed);
        Assert.IsTrue(server.Pending(), "The check did not connect to the server.");
    }

    private static int GetClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
