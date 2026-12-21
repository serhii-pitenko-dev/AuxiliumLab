using System.Globalization;
using System.Net;
using System.Net.Sockets;
using AiSandBox.Host.Health;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace AiSandBox.Host.UnitTests;

// Not parallel: Serilog writes through a process-wide logger, so another test host would take the log entries.
[TestClass]
[DoNotParallelize]
public sealed class DatabaseHealthEndpointTests
{
    private const string Secret = "s3cr3t-5f0c";

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public Task MissingConnectionStringIsUnhealthy() => AssertUnhealthyAsync(null);

    [TestMethod]
    [DataRow($"Host=127.0.0.1;Port={Secret};Username=u;Password={Secret}", DisplayName = "Invalid port")]
    [DataRow($"Host=127.0.0.1;{Secret}=1", DisplayName = "Unknown keyword")]
    [DataRow($"postgresql://u:{Secret}@127.0.0.1/db", DisplayName = "URI")]
    [DataRow($"Username=u;Password={Secret}", DisplayName = "No host")]
    public Task MalformedConnectionStringIsUnhealthy(string connectionString) => AssertUnhealthyAsync(connectionString);

    [TestMethod]
    public Task UnreachableDatabaseIsUnhealthy() =>
        AssertUnhealthyAsync($"Host=127.0.0.1;Port={GetClosedPort()};Username=u;Password={Secret}");

    private async Task AssertUnhealthyAsync(string? connectionString)
    {
        var log = new CollectingSink();
        await using var factory = new WebApplicationFactory<Program>();
        await using var configuredFactory = factory.WithWebHostBuilder(builder => builder
            .ConfigureAppConfiguration(configuration =>
            {
                // Without the sources of the machine that runs the test: user secrets and environment variables.
                configuration.Sources.Clear();
                configuration.AddInMemoryCollection([new("ConnectionStrings:AiSandBox", connectionString)]);
            })
            .ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(log)));
        using var client = configuredFactory.CreateClient();
        Assert.AreEqual(
            connectionString,
            configuredFactory.Services.GetRequiredService<IConfiguration>().GetConnectionString("AiSandBox"));

        using var health = await client.GetAsync("/api/health", TestContext.CancellationToken);
        using var database = await client.GetAsync("/api/health/database", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, health.StatusCode);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, database.StatusCode);
        Assert.AreEqual(
            """{"status":"Unhealthy"}""",
            await database.Content.ReadAsStringAsync(TestContext.CancellationToken));

        var entries = log.Snapshot();
        Assert.ContainsSingle(entry => entry.Level == LogEventLevel.Warning && IsFromDatabaseCheck(entry), entries);
        foreach (var entry in entries)
        {
            var text = $"{entry.RenderMessage(CultureInfo.InvariantCulture)} {string.Join(' ', entry.Properties)} {entry.Exception}";
            Assert.DoesNotContain(Secret, text);
        }
    }

    private static bool IsFromDatabaseCheck(LogEvent entry) =>
        entry.Properties.TryGetValue(Constants.SourceContextPropertyName, out var source)
        && source is ScalarValue { Value: string name }
        && name == typeof(DatabaseHealthCheck).FullName;

    private static int GetClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Host's logger configuration picks up the sinks registered in the container.</summary>
    private sealed class CollectingSink : ILogEventSink
    {
        private readonly Lock gate = new();
        private readonly List<LogEvent> entries = [];

        public void Emit(LogEvent logEvent) { lock (gate) { entries.Add(logEvent); } }

        public LogEvent[] Snapshot() { lock (gate) { return [.. entries]; } }
    }
}
