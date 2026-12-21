using System.Diagnostics;
using System.Globalization;
using System.Net;
using AiSandBox.Host.Health;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace AiSandBox.Tests.Shared;

/// <summary>
/// Host in memory that knows only the given connection string: appsettings, user secrets and environment variables of
/// the machine are removed. Collects the log. Compiled into every test project that calls the health endpoints.
/// Serilog writes through a process-wide logger, so test classes that use this host need [DoNotParallelize].
/// </summary>
internal sealed class HealthTestHost : WebApplicationFactory<Program>
{
    public const string HealthyBody = """{"status":"Healthy"}""";
    public const string UnhealthyBody = """{"status":"Unhealthy"}""";

    private readonly string? connectionString;
    private readonly CollectingSink log = new();

    private HealthTestHost(string? connectionString) => this.connectionString = connectionString;

    public static HealthTestHost WithConnectionString(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new HealthTestHost(connectionString);
    }

    public static HealthTestHost WithoutConnectionString() => new(null);

    // Host resets the process-wide logger at the end of its own RunAsync, which can be after the base class has
    // returned. Without waiting it could close the log of the host of the next test.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        var elapsed = Stopwatch.StartNew();
        while (!ReferenceEquals(Log.Logger, Logger.None))
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(30))
            {
                throw new TimeoutException("Host did not close its log.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .ConfigureAppConfiguration(configuration =>
        {
            configuration.Sources.Clear();
            if (connectionString is not null)
            {
                configuration.AddInMemoryCollection([new("ConnectionStrings:AiSandBox", connectionString)]);
            }
        })
        .ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(log));

    /// <summary>
    /// Calls both health endpoints: Host is healthy, the database is not, the check logs one Warning and nothing logged
    /// contains one of the secrets.
    /// </summary>
    public async Task AssertDatabaseUnhealthyAsync(string[] secrets, CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        // Proves that the test host really has this value, or no such key at all.
        var setting = Services.GetRequiredService<IConfiguration>().GetSection("ConnectionStrings:AiSandBox");
        Assert.AreEqual(connectionString is not null, setting.Exists());
        Assert.AreEqual(connectionString, setting.Value);

        await AssertResponseAsync(client, "/api/health", HttpStatusCode.OK, HealthyBody, cancellationToken);
        await AssertResponseAsync(
            client, "/api/health/database", HttpStatusCode.ServiceUnavailable, UnhealthyBody, cancellationToken);

        var entries = log.Snapshot();
        Assert.ContainsSingle(entry => entry.Level == LogEventLevel.Warning && IsFromDatabaseCheck(entry), entries);
        foreach (var entry in entries)
        {
            var text = $"{entry.RenderMessage(CultureInfo.InvariantCulture)} {string.Join(' ', entry.Properties)} {entry.Exception}";
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, text);
            }
        }
    }

    public static async Task AssertResponseAsync(
        HttpClient client, string path, HttpStatusCode status, string body, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(path, cancellationToken);
        Assert.AreEqual(status, response.StatusCode);
        Assert.AreEqual(body, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    private static bool IsFromDatabaseCheck(LogEvent entry) =>
        entry.Properties.TryGetValue(Constants.SourceContextPropertyName, out var source)
        && source is ScalarValue { Value: string name }
        && name == typeof(DatabaseHealthCheck).FullName;

    /// <summary>Host's logger configuration picks up the sinks registered in the container.</summary>
    private sealed class CollectingSink : ILogEventSink
    {
        private readonly Lock gate = new();
        private readonly List<LogEvent> entries = [];

        public void Emit(LogEvent logEvent) { lock (gate) { entries.Add(logEvent); } }

        public LogEvent[] Snapshot() { lock (gate) { return [.. entries]; } }
    }
}
